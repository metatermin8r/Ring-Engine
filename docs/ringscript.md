# RingScript

Ring Engine's mission scripting language: a small Lisp-style language modelled on
the one in Halo: Combat Evolved. Missions, the debug console and automation all
use the same interpreter (Law 8).

Try it:

```
dotnet run --project src/Tool -- script data/scripts/demo.rsc
```

In the console, `:reference` lists every function. That list is generated from
the tables the compiler reads, so it is always current.

## Scripts in a level

Write the script in `/data`. With its level open in [Builder](builder.md#the-script), saving
the file is all it takes: the Script tab shows it, what each script is doing, and any
mistakes. Without Builder, put it into its level with:

```
dotnet run --project src/Tool -- import-script data/levels/demo.rsc
```

That finds `levels/demo.scenario` by the file's place. If the script has mistakes
they are listed and the level is left alone. Import again after each change. To
try a level's script in the console, use
`dotnet run --project src/Tool -- script levels/demo.scenario`.

Scripts refer to placed objects by the names given to them in the level, without
quotes:

```
(object_destroy stack_top)
(sleep (seconds 1))
(object_create stack_top)
```

[Encounters and squads](encounters.md) are written the same way: `yard` for an encounter,
and `yard/gate` for one squad of it.

```
(ai_place yard/gate)
```

So are the level's trigger volumes and cutscene flags, which are placed in
[Builder](builder.md). Each kind has names of its own, so a volume and a flag can share
one.

## Objects, lists, volumes and flags

These are Halo's, with Halo's names.

**An object** is one thing that exists in the level. A name stands for the object made
from that placement, and `none` stands for no object. Asking anything of an object that
has been removed, or of `none`, does nothing and gives false, 0 or `none`.

**A list of objects** comes from `(players)`, from `(ai_actors yard)`, or from one object,
which is a list of one wherever a list is expected. A list is of the moment it was made:
keep it in a global and newcomers are not in it. Anything removed from the level drops
out of every list. `(players)` is in player order. `(ai_actors yard)` is in the order
the level places them, and leaves out the dead, who are removed as they die.

**A trigger volume** is a box. A script asks whether one object, any of a list, or all
of a list are inside, which means their centers are. All of an empty list is true, so
test `volume_test_objects` if nobody being left should not count.

A volume marked `keeps_actors_out` is one nobody on foot plans a way through or walks
into: they go round it as round a parked vehicle. Lay one over ground that a script
makes hurt. Someone already inside can walk out, and a player goes where they like.

`(volume_return_objects pit)` is a list of the characters, vehicles and crates inside,
in the order they were made. It is Halo 2's.

**A cutscene flag** is a place and a direction. `object_teleport` puts an object's center
there, and `object_set_facing` turns it the way the flag faces.

**Making an effect.** A script names an `effect` by its path in quotes, as it names a
sound, and importing the script lists it in the level.

| Verb | What it does |
|---|---|
| `(effect_new "effects/explosion" spot)` | Makes the effect at a cutscene flag: its bursts, its sound, and its [decal](sandbox.md#decals) if there is a surface within half a meter under the flag. It hurts nothing: that is `damage_new`. Halo: Combat Evolved's |
| `(effect_new_on_object_marker "effects/explosion" box "top")` | Makes the effect at one of an object's markers, where that marker is with the object at rest. `""` for the object's middle. An object with no such marker gets nothing. The effect stays where it was made. Halo: Combat Evolved's |

The game knows which clip a thing is playing and never how that has posed it. So a
marker on an arm is where the arm hangs at rest, not where a clip has swung it. Halo's
follows the pose.

**Hurting things.** A script names a `damage_effect` by its path in quotes, as it names a
sound, and importing the script lists it in the level.

| Verb | What it does |
|---|---|
| `(damage_new "globals/lava" spot)` | Does the damage effect at a cutscene flag, to everything within its `radius`, as an explosion there would. An effect with no radius reaches nothing |
| `(damage_object "globals/lava" box)` | Does it to one object, whatever its radius |
| `(damage_objects "globals/lava" (ai_actors yard))` | Does it to every object in a list. Halo 2's |
| `(damage_players "globals/lava")` | Does it to every player. Halo 2's |

This is how Halo makes ground that hurts, such as lava: nothing about the surface does
it. A script does, to whatever is in a volume laid over it:

```
(script continuous lava
  (damage_objects "globals/lava" (volume_return_objects pit))
  (sleep 15))
```

The yard's orange slab past the pillars is lava made this way, and the volume over it
keeps actors out.

```
(global object_list squad none)

(script startup ambush
  (sleep_until (volume_test_objects doorway (players)) 10)
  (ai_place yard/gate)
  (set squad (ai_actors yard/gate))
  (object_teleport (list_get (players) 0) lookout)
  (object_set_facing (list_get (players) 0) lookout))
```

A placed object marked *not placed: automatically* is left out of the level until a
script makes it with `object_create`.

A player turned with `object_set_facing` goes on looking that way, and looks about
from there.

## Saving, winning and losing

These too are Halo's. [Checkpoints](simulation.md) says what a save holds and when one is
safe.

| Function | Does |
|---|---|
| `(game_save)` | Saves as soon as it is safe. Gives up after 8 seconds |
| `(game_save_no_timeout)` | Saves as soon as it is safe, however long that takes |
| `(game_save_totally_unsafe)` | Saves at the end of this tick, whatever is happening |
| `(game_save_cancel)` | Drops a save that is still waiting |
| `(game_saving)` | True while a save is waiting |
| `(game_safe_to_save)` | True if a save would be made now |
| `(game_lost)` | Goes back to the last checkpoint at the end of this tick |
| `(game_revert)` | The same, for testing |
| `(game_reverted)` | True during the first tick after going back |
| `(game_won)` | Ends the level as won. Game then starts the level its scenario names in `next_level`, if any |
| `(map_reset)` | Starts the level again from the beginning at the end of this tick, with the same seed, as in Halo |
| `(map_name "levels/yard")` | Asks for another level, by its tag path. For testing, as in Halo. Game starts it, Builder opens it, and anything else only says it cannot |
| `(game_difficulty_get)` | How hard the level is: `easy`, `normal`, `hard` or `impossible` |
| `(game_difficulty_set hard)` | Sets it for the next time the level starts |

Asking for a save while one is waiting replaces the one that was waiting. Use the
unsafe kind at the start of a level, so that dying always has somewhere to go back to.
Call a save off when the situation is already lost.

The four difficulties are words of the language, so `(= (game_difficulty_get) hard)`
needs no quotes. What each one changes is in [the sandbox](sandbox.md).

```
(script startup landing
  (game_save_totally_unsafe)
  (sleep_until (volume_test_objects beach (players)) 10)
  (ai_place beach)
  (sleep_until (= (ai_living_count beach) 0))
  (game_save_no_timeout))
```

Going back to a checkpoint takes the scripts back with everything else. A script that
was asleep at the save is asleep again, with the same time left, and globals have the
values they had. `(game_time)` goes back too. The player's view goes back to where it
pointed at the save.

## The display

These are Halo's too. They change what the player sees, and all of it is saved with a
checkpoint.

| Function | Does |
|---|---|
| `(show_hud false)` | Hides the whole display, except for text |
| `(hud_show_health false)`, `hud_show_shield`, `hud_show_crosshair`, `hud_show_motion_sensor` | Hides one part |
| `(hud_blink_health true)`, `hud_blink_shield`, `hud_blink_motion_sensor` | Sets one part flashing, to point it out to the player, until told to stop |
| `(unit_set_desired_flashlight_state guard true)`, `(unit_get_current_flashlight_state guard)` | Turns a biped's flashlight on or off, and asks whether it is on |
| `(unit_set_active_camo guard true 2)` | Camouflages a biped, or uncovers it, fading over that many seconds. 0 for the usual three |
| `(cheat_active_camouflage true)` | Camouflages the player. For trying a level out |
| `(hud_set_objective_text clear_room)` | Makes a message the objective, and shows it for a few seconds |
| `(hud_set_help_text hint)` | Makes a message the help text |
| `(show_hud_help_text true)` | Shows the help text, or hides it |
| `(hud_set_timer_time 1 30)` | Sets the timer to minutes and seconds, starts it and shows it |
| `(hud_set_timer_warning_time 0 10)` | Below this, the timer turns red |
| `(show_hud_timer false)`, `(pause_hud_timer true)` | Hides the timer, or stops it where it is |
| `(hud_get_timer_ticks)` | The ticks left on the timer |
| `(activate_nav_point_flag default (list_get (players) 0) door 1)` | Shows that player a marker on a cutscene flag, 1 m above it |
| `(activate_nav_point_object default (list_get (players) 0) crate 1)` | The same on an object. It goes when the object does |
| `(deactivate_nav_point_flag (list_get (players) 0) door)`, `deactivate_nav_point_object` | Takes a marker off |
| `(activate_team_nav_point_flag default player door 1)`, `activate_team_nav_point_object`, `deactivate_team_nav_point_flag`, `deactivate_team_nav_point_object` | The same for a side. Only the player's side has anyone to show a marker to, so one for any other side does nothing |
| `(hud_set_timer_position 40 30 bottom_left)` | Puts the timer that far across and down from a corner: `top_left`, `top_right`, `bottom_left`, `bottom_right` or `center` |
| `(enable_hud_help_flash true)`, `(hud_help_flash_restart)` | Sets the help text flashing, half a second lit and half dark, or stops it. Restarting begins again from lit |
| `(hud_clear_messages)` | Takes away what is only shown for a while, which is the objective |

**Messages** are named lines of text that belong to the level. Write them in a file
beside the script with the same name, ending in `.messages`, one to a line:

```
; data/levels/demo.messages
clear_room = Clear the room
hint = Press E to pick up a weapon
```

`import-script` reads it along with the script, and the level's messages become what
it holds. Scripts name a message without quotes. With no such file, the level keeps
the messages it has, which can also be changed in [Lifeworker](tags.md).

**Markers** come in kinds. `default` is always there, and the level's `globals` tag can
add up to 16 more, each with a name and a color. At most 16 markers show at once.

**What the player has done** with the controls is remembered until a script clears it,
which is how a level teaches them:

| Function | True once the player has |
|---|---|
| `(player_action_test_jump)` | Pressed jump |
| `(player_action_test_primary_trigger)` | Pressed fire |
| `(player_action_test_grenade_trigger)` | Pressed the grenade button |
| `(player_action_test_action)` | Pressed the pick-up button |
| `(player_action_test_look_relative_up)`, `_down`, `_left`, `_right` | Looked that way |
| `(player_action_test_look_relative_all_directions)` | Looked all four ways |
| `(player_action_test_move_relative_all_directions)` | Moved forward, back, left and right |
| `(player_action_test_reset)` | Clears them all |

Looking is measured from where the player was looking when the tests were last cleared.

`(player_action_test_zoom)` is true once the player has pressed the zoom button, and
`(players_unzoom_all)` takes them out of their weapon's zoom. Halo's tests for accept
and back are not here: the game has no such buttons yet.

```
(script startup lesson
  (hud_set_help_text hint)
  (show_hud_help_text true)
  (player_action_test_reset)
  (sleep_until (player_action_test_action) 5)
  (show_hud_help_text false))
```

## Shaking the view

A script can shake the player's view and their controller, as in Halo, for a tremor or
a ship going down. Set how much, start it, and stop it later.

| Function | What it does |
|---|---|
| `(player_effect_set_max_translation 0 0.02 0.02)` | The most the view moves: sideways, up and down, and to and fro, in meters |
| `(player_effect_set_max_rotation 0 1 1)` | The most it turns: yaw, pitch and roll, in degrees |
| `(player_effect_set_max_vibrate 0.6 0.3)` | How hard a controller's two motors shake, each from 0 to 1 |
| `(player_effect_start 0.8 2)` | Starts it rising to this strength, from 0 to 1, over this many seconds. It then holds |
| `(player_effect_stop 3)` | Lets it die away over this many seconds |

Nothing shakes until it is started. The settings and how far it has got are in the
state block, so going back to a checkpoint puts the shake back as it was.

## Sound

`sound_impulse_start`, `sound_impulse_time` and `sound_impulse_stop` play a sound, say how
long it has left, and stop it. See [sound](sound.md).

## Cameras and cutscenes

A cutscene runs in the live level, as in Halo: everything else carries on, so a script
that wants people to stand still must tell them to. The names and meanings are Halo's.

| Verb | What it does |
|---|---|
| `(cinematic_start)`, `(cinematic_stop)` | Begins and ends a cutscene. In between, the display is hidden and the player can skip to the end with Enter |
| `(cinematic_show_letterbox true)` | Shows or hides the bars at the top and bottom |
| `(camera_control true)` | Gives the camera to scripts, or back to the player |
| `(camera_set gate 120)` | Moves the camera to a camera point over 120 ticks. With 0 it cuts |
| `(camera_set_relative behind 0 truck)` | The same, with the point measured from an object, so the camera moves and turns with it |
| `(camera_set_first_person guard)` | Puts the camera at a biped's eyes |
| `(camera_time)` | The ticks left until the camera gets where it was last sent |
| `(fade_out 0 0 0 30)` | Fades the screen to a color (red, green and blue from 0 to 1) over 30 ticks. It stays |
| `(fade_in 0 0 0 30)` | Starts the screen at a color and clears it over 30 ticks |
| `(cinematic_set_title chapter)`, `(cinematic_set_title_delayed chapter 1.5)` | Shows a title now, or after some seconds |
| `(player_enable_input false)` | Turns the player's controls off. They can still look around |
| `(player_camera_control false)` | Stops them looking around too |

```
(script static void arrival
  (fade_out 0 0 0 0)
  (cinematic_start)
  (cinematic_show_letterbox true)
  (player_enable_input false)
  (camera_control true)
  (camera_set gate_wide 0)
  (fade_in 0 0 0 45)
  (camera_set gate_close 180)
  (sleep (camera_time))
  (camera_control false)
  (cinematic_show_letterbox false)
  (player_enable_input true)
  (cinematic_stop))
```

- **Camera points** are placed in [Builder](builder.md), and named without quotes.
- **A camera move does not hold the script up.** The script carries on at once, and
  sleeps for `(camera_time)` if it wants to wait. Moves ease in and out.
- **A move that interrupts another** starts from wherever that one had got to. The first
  move of all starts from the player's eyes.
- **Skipping** runs the level on, without drawing or sound, until `cinematic_stop`. The
  level is then exactly as if the cutscene had been watched, so a script needs nothing
  extra to allow for it. The test room runs about 12,000 ticks a second this way.
- **Titles** are written in a file beside the script, ending in `.titles`, one
  `name = text` to a line, as messages are. `import-script` reads it. Where a title
  goes, its size, colors and times are set on the level in [Lifeworker](tags.md), and
  importing again keeps them. Four can be up at once.
- With the camera taken and not yet sent anywhere, it still sees what the player sees.

**Clips.** A script can have a character play any clip of an animation graph, by the
name it was imported under. See [animation](animation.md).

| Verb | What it does |
|---|---|
| `(custom_animation guard "objects/characters/trooper/trooper" "wave" true)` | Has a biped play a clip once. `true` eases into it, `false` cuts to it. Gives `false` if it could not |
| `(custom_animation_list (ai_actors friends) "..." "wave" true)` | The same for every biped in a list |
| `(unit_custom_animation_at_frame guard "..." "wave" false 20)` | Starts on a frame of the clip |
| `(custom_animation_loop guard "..." "sit" true)` | Goes round until stopped. From Halo 2 |
| `(unit_stop_custom_animation guard)` | Stops it |
| `(unit_get_custom_animation_time guard)` | The ticks it has left |
| `(unit_is_playing_custom_animation guard)` | Whether one is playing. From Halo 3 |

- The graph is named by its tag's path in quotes, without the type, as a sound is.
  `import-script` checks that it exists and lists it in the level.
- It need not be the character's own graph: bones are matched by name, so a graph of
  cutscene clips made for the same skeleton works.
- A script waits for a clip by sleeping for the ticks it has left, as for a sound.
- While it plays, the biped does not walk, fire or use anything, whoever controls it.
  It can still turn, be pushed and be hurt.

## The basics

Everything is written `(function argument argument ...)`. Comments start with
`;`, or go between `;*` and `*;`.

```
(global short waves_left 3)

(script static boolean waves_done
  (= waves_left 0))

(script startup mission
  (print "Hold the landing pad.")
  (sleep (seconds 2))
  (sleep_until (waves_done))
  (print "Mission complete."))
```

**Variables are global only**, as in Halo: CE. Scripts take no arguments.

| Type | Holds |
|---|---|
| `boolean` | `true` or `false` |
| `short` | Whole number, -32,768 to 32,767 |
| `long` | Whole number, about ±2.1 billion |
| `real` | Number with a fraction |
| `string` | Text written in the script file |
| `object` | One object, or `none` |
| `object_list` | A list of objects, or `none` for the empty list |

Number types convert automatically. Going from `real` to a whole number drops the
fraction, and a value that does not fit becomes the nearest one that does.
Arithmetic on whole numbers stays exact; one `real` makes the whole operation
`real`, and `/` always gives a `real`.

## Script kinds

| Kind | Behavior |
|---|---|
| `startup` | Runs once, from the first tick |
| `dormant` | Waits for `(wake name)`, then runs once |
| `continuous` | Runs over and over, starting again on the tick after it finishes |
| `static` | Called by other scripts as `(name)`, and returns a value of its type |

Scripts run in the order they appear in the file. A woken script starts on the
next tick, whatever the order.

## Time

The simulation runs at 60 ticks per second, and `sleep` counts ticks. Write
`(sleep (seconds 2))` so that scripts survive a change of tick rate.

`(sleep_until condition interval timeout)` tests the condition straight away,
then every `interval` ticks (default: one second). It returns `false` if
`timeout` ticks pass first. With no timeout it waits forever.

`sleep` and `sleep_forever` can also pause another script by name, and `wake`
resumes it.

## When something goes wrong

Mistakes the compiler can see are reported together, with line numbers. A script
that fails while running, such as by dividing by zero, is stopped and reported,
and the others carry on. So is one that does too much in a single tick.

## Limits

| Limit | Value |
|---|---|
| Startup, dormant and continuous scripts | 128 (static scripts are unlimited) |
| Globals | 256 |
| Nesting while running | 64 |
| Steps per script per tick | 10,000 |
| Lists of objects in use at once | 48, of up to 64 objects each |

A list is in use while a global holds it or an expression is partway through using it.
The rest are cleared out after every tick, and sooner if room runs out, so a script can
make any number of them. A script that needs a list when all 48 are held is stopped and
reported.

These are in `ScriptLimits.cs`. They take 210 KB of the
[state block](simulation.md), which every checkpoint and rewind snapshot includes.

## How saving works

The interpreter never uses C#'s own call stack to remember where a script is. Each
script has its own small stacks in `ScriptState`, made only of plain numbers, so a
snapshot is a straight copy. A snapshot loads only into the level that made it, and
damaged ones are rejected.

## The console

Console expressions run immediately, between ticks. They can call anything a
script can, but they cannot sleep, and cannot store text that is not already in
the script file.

`bind`, `unbind`, `print_binds`, `player0_look_invert_pitch`, `look_sensitivity`,
`controller_stick_layout` and `controller_dead_zone` change the player's own controls. See [sandbox](sandbox.md#your-own-controls). They
change nothing in a level, and do nothing where nobody is at the controls.

`(cheat_bump_possession true)` is one for trying a level out: from then on, walking
into another biped makes you them. It is Halo's cheat of that name. See
[Builder](builder.md#playing).
