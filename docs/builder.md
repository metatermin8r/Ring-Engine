# Builder

The level editor. It is the engine with editing windows around it: the level you are
editing is also running.

```
dotnet run --project src/Builder -- levels/demo.scenario
```

## The panels

| Panel | Holds |
|---|---|
| Level, in the middle | The running level, with the controls for moving things and *Show...* over it |
| Script, behind Level | The level's [script](#the-script), and what each part of it is doing |
| Contents, on the left | Everything in the level, with a search, and *Add* |
| Properties, on the right | The details of what is selected. With nothing selected, the settings of the level itself |
| Assets, along the bottom | What can be placed, as tiles to [drag into the level](#editing) |
| Squads, behind Assets | One encounter at a time, with a row for each [squad](#encounters-and-squads) |
| Console, behind Assets | What has happened, and a line for [RingScript](ringscript.md) |
| Problems, behind Assets | What is wrong with the level. Its tab says how many. Click one to go to it |

Drag the line between two panels to resize both. Drag a panel by its tab to put it
somewhere else, or beside another's tab to share its place. The arrangement is remembered
for next time. **View > Reset layout** puts everything back.

The toolbar saves, undoes, plays and runs the level, and sets the difficulty. The bar along
the bottom shows the level's name, the tick, where the camera is, whether pathfinding is out
of date, and the console's last line: click that to see the rest.

**Level settings** are what Properties shows after clicking empty sky, a level's own walls,
or the level's name at the top of Contents: who the player is, the sky, the weather, the next
level and so on. Under them it says whether pathfinding and baked light have been made, with
a button to make each, and which file the walls and floors came from.

## Getting around

Hold the right mouse button in the level to look. While holding it, W A S D move, E
and Q go up and down, and Shift goes faster.

**The level's walls and floors** are drawn and cannot be picked or moved: they come
from a level editor. See [levels](levels.md). When they are imported again, the level
starts again with you where you were.

**Tags saved elsewhere are picked up by themselves.** Once a second Builder looks for
tags that another program has saved, such as a model in Lifeworker or an import by Tool.
It reads them again and the level carries on: nothing starts over, and the console
says what was reloaded. A tag that can no longer be read is reported there and replaced
by a stand-in. A level with unsaved changes here is never overwritten by its file.

**So is the file the level's walls and floors came from.** When a level editor exports
over it, Builder imports it again, as Tool's `import-level` would, and the level starts
again with you where you were. Save the level first if it has unsaved changes: until
then the console says the file is waiting. Pathfinding and baked light are not
made again by this: the level says when they are out of date.

**Your controls** are under *View > Controls...*: the same window as F1 in Game.

## Editing

- **Find:** open a folder in Contents, or type in its search box to look through names and
  types.
- **Place one:** drag its tile from Assets into the level. A white outline shows where it will
  rest: on whatever is under the mouse, or on the ground. Esc, or letting go anywhere else,
  calls it off.
- **Place several:** click its tile, then click in the level once for each. Esc stops placing.
- **Search assets:** the list on the left narrows the tiles to one kind, and says how many the
  search finds of each. Several words can be typed in any order: `trooper serg` finds the
  trooper's sergeant. Under a tile's name is its kind, or its folder if another of that kind
  has the same name. A dim tile is a character or position with no squad or encounter chosen
  for it yet.
- **Pictures:** each tile shows the thing itself, drawn by the engine a moment after you first
  see it, and again when its tag is saved. A character holds its weapon. Something with no
  model shows its simple shape, and something with nothing to draw keeps its icon.
- **Markers:** places and boxes that are not tags, such as a player
  start, are under *Add* in Contents too.
- **Select:** click an object, or its name in Contents. Double-click a name to go to
  it. Selecting something in the level opens its folder.
- **Move and rotate:** drag the handles. *Snap* moves in steps of 0.25 m and turns
  in steps of 15°.
- **Exact values:** type them in Properties. Hold Ctrl and click a number
  to type it.
- **Hide:** rest the mouse on a line of Contents and click the eye at its end, or press H
  for what is selected. See [Hiding things](#hiding-things).
- **Edit what it is:** *Edit tag*, in Properties, opens its tag in Lifeworker. So does a right
  click on it in Contents or on its tile in Assets. See
  [Changing what something is](#changing-what-something-is).

| Key | Does |
|---|---|
| Tab | Play, and go back to editing |
| F8, while playing | Become whoever is in the middle of the view |
| Backspace, while playing | Change the camera: first person, third person, watching |
| F9 | Record. While editing it asks for set-up lines first |
| F5, F6, F7 | Run or pause, run one tick, reset |
| Scenario > Difficulty | Start the level again as easy, normal, hard or impossible |
| W, E | Move, rotate |
| F | Look at the selected object |
| H | Hide the selected object, or show it again |
| Ctrl+click | Send the selected biped there |
| Ctrl+D, Delete | Duplicate, delete |
| Ctrl+Z, Ctrl+Y | Undo, redo |
| Ctrl+S | Save |

Nothing is saved until you press Save.

## Hiding things

Hide a roof to work under it, or a crowd to click what is behind it. What is hidden is not
drawn and clicks pass through it. It is dim in Contents, with a crossed-out eye that shows it
again. The eye of a folder, an encounter or a squad hides everything inside. After a search,
a folder's eye hides only what the search found.

**It changes nothing in the level.** It is not saved, and the level runs as if nothing were
hidden: a hidden wall still stops people. While you play, everything shows. Opening a level
starts with nothing hidden.

- While anything is hidden, a button over the level says how many things are. Click it to show
  them all. **View > Show everything hidden** does the same.
- Something hidden can still be selected in Contents, which outlines where it is.
- A hidden character takes its weapon with it, and a hidden lamp its light. Baked light stays.
- The level's own walls and floors cannot be hidden.

## Changing what something is

A placed crate says where it is. What a crate *is*, such as its mass, is in its tag, and is
edited in [Lifeworker](tags.md). **Edit tag** opens it there, and so does *Open* beside any tag
named in Properties. Save it in Lifeworker and the level here changes within a second.

A tag is shared: a change to it changes everything made from it, in every level.

More tags open in the same Lifeworker window while it is open. It stays open when Builder
closes. One you started yourself is separate, and Builder does not use it.

## Trigger volumes, cutscene flags and camera points

All three are for [scripts](ringscript.md), and are under *Markers* in Contents.

- **A trigger volume** is a box that a script can test. Press *Add* in Contents, pick
  *Trigger volume* and click the ground: a box 4 m square and 3 m high stands there.
  Move and turn it with the handles, which hold it by its middle. Set its size in
  Properties. As in Halo, the level stores one corner and how far the box
  reaches from it, so changing the size moves the far sides and leaves that corner
  where it is. The box is brighter while the player is inside.
- **A cutscene flag** is a place and a direction. Pick *Cutscene flag* under *Add* and click the
  ground. It goes at the height of a person's middle and faces the way you are looking,
  because a script that moves someone to a flag puts their center there.
- **A decal** is a mark on a surface that is part of the level: see
  [decals](sandbox.md#decals). Choose *Decals* in Assets, pick a `decal` tag and click a
  wall or a floor. It goes exactly where you click, facing out of that surface, and
  the grid does not move it. It is refused on anything but the level and scenery. While *Decals* or *Everything* is chosen in Assets, each one has a dot and a short
  line out of its surface. Move it with the handles along its surface: it shows only
  where there is a surface within its radius. Roll, in Properties, turns
  it round. Clicking a decal in the level does not select it: use its name in the list.
- **A fog plane** is a level rectangle with fog under it: see
  [sky and fog](levels.md#sky-and-fog). Choose *Fog planes* in Assets, pick a `fog` tag
  and click the ground. Its top goes 1.5 m above where you click. While *Fog
  planes* or *Everything* is chosen there, each one's top is outlined. Move and turn it with the handles, and set its width
  and length in Properties.
- **A camera point** is where a script puts the camera for a cutscene. As in Halo's
  editor, it is made from the view: fly to what you want to see, press *Add* in
  Contents and pick *Camera point from this view*. It is drawn as the corners of what it
  sees. With one selected, *Look through it* puts the view there, and *Move it to this
  view* brings it to where you are looking from. Roll, and how much it sees from top
  to bottom, are set in Properties; the editor's own view shows neither.

Each gets a name, such as `volume_1`. Change it in Properties to something
a script will read well. Names use lower case letters, digits and underscores.

To keep an object out of the level until a script creates it, tick *automatically*
under *Not placed* in its properties. It is still listed, and it is where the script
will put it, but it is not there after a reset.

## Playing

Press **Tab** to play inside the level you are editing. Tab or Esc goes back to
editing, with the level still running. The controls are in
[the sandbox guide](sandbox.md).

Who you become is whoever is selected, as Halo's editor takes over the unit that was
clicked. Click them in the level, or in Contents, then press Tab. The words
beside the Play button say who it will be before you press it.

| Selected | Tab makes you |
|---|---|
| A biped, a squad's starting location included | That biped |
| A vehicle with a driver | Its driver |
| A vehicle with nobody driving | The player, put straight into its driver's seat |
| Anything else, or nothing | The level's player. With none yet, one is made where the camera is |

To change who you are without leaving the level, turn on
**Scenario > Take over whoever I walk into**, or type `(cheat_bump_possession true)` in
the console. It is Halo's cheat of that name. Walking into another biped then makes you
them, and your old body stops where you left it. An actor you take over stops thinking
until you leave it. It stays on through a reset, until you turn it off.

**F8** while playing makes you whoever is in the middle of the view, however far off:
the same choice as clicking them and pressing Tab, without leaving the level.

**Backspace** while playing changes the camera, as in Halo's editor. First person is
through your own eyes. Third person is from behind and above. Watching stays where the
third-person camera was and turns to keep you in view, which is the one for seeing a
take from the outside. The camera changes only what is drawn: the level, and a
recording, are the same from any of them.

A cutscene is only shown while playing. While editing, the view stays yours, and the
cutscene's script still runs. While one plays, Enter skips it.

*Player start*, which is under *Add* in Contents, marks where the player
can begin. Who the player is comes from the `player` field in the level settings.

## Glass

While editing, each piece of the level that can break has a pale box round it and the
word "breakable". One that has broken in the running level is red and says "broken".
Which pieces break is set on the level model's materials: see [levels](levels.md#glass).

## Recording

Press F9 while playing to start recording what you do, as Halo's editor records
whoever has been taken over. The level panel says how long it has been going. Press F9
again, or Tab or Esc, to stop. The level waits where it ended, and a box asks for a
name. Letters, digits and underscores only, because scripts write it as a bare word.

- What is recorded is the biped you are playing, or the vehicle you are driving. To
  record someone else, select them before pressing Tab. To record a vehicle, select it
  and press Tab: you start in its driver's seat.
- Walking into someone does not take them over during a take, since a take is of one
  unit. It comes back on when the take ends.
- Recording starts wherever you are. To record a ship from where it stands, get in and
  press F9 before taking off.
- **F9 while editing** asks first for script lines to run before the take, as Halo's
  editor does, then starts playing and recording at once. The lines put things where
  they should be, such as `(object_teleport crate_1 by_the_door)`. They are kept with
  the recording and run again when it is checked.
- A scene of several units is made a take at a time, with the earlier takes playing.
  In that box, *Record alongside* has a button for each recording in the level: it
  adds the lines that put its unit at its start and play it.
- When it is named, the recording is played once more from its start in a level that
  has just begun, and the console says whether it ended where you did. If not,
  something was different when you recorded: you were already moving, or something in
  the way had moved. A script will get what the fresh level gave.
- **Scenario > Recordings** lists them. Each can be played on whatever is selected,
  from its start or from where that is, and deleted.
- Save the level to keep a recording. Ctrl+Z takes one back out.

See [sandbox](sandbox.md#recordings) for playing them from scripts.

## Pathfinding

**Scenario > Generate Pathfinding** works out where characters can walk, and turns on
*Paths* to show it. The bar along the
bottom says so in orange when the level has changed since: click the words to do it again. Then select a trooper and
**Ctrl+click** to send it somewhere.
See [navigation](navigation.md).

## Lighting

**Scenario > Generate Lighting** bakes the light on the level's walls and floors, from
its sky, and writes it to disk at once. **Generate Lighting, Final** takes longer and
looks better. Builder stops while it works: a second or two for a small level. See
[levels](levels.md#light).

## Encounters and squads

Characters that think for themselves are placed in squads, and squads belong to
[encounters](encounters.md). The **Squads** tab, along the bottom, shows one encounter at a
time, with a row for each squad:

1. Press **New encounter**, then **New squad**.
2. Choose *Who* they are, press the **+** beside *Count*, and click in the level for each one.
3. For places to fight from, press the **+** after the last group letter and click in the
   level. That makes a new group. A letter at the top of the table places more in its group.
4. Click the box under a letter to let that squad use the group. *Fight*, *Search* and *Guard*,
   and *Attacking* and *Defending*, choose which use of the positions the boxes show.
5. For a patrol, press the button under *Route* and click along the way. Then set *Starts by*
   to one of the route ones.

| Column | Setting in [encounters](encounters.md) |
|---|---|
| Who, Count | `actor_type`, `count` |
| Starts by | `initial_state` |
| After a fight | `return_state` |
| A, B, C and so on | `attacking`, `defending` and the four like them |
| Platoon | `platoon` |
| Falls back to | `maneuver_to_squad` |
| Route | How many `move_positions` it has |

**New platoon** adds a group of squads that change together. Each one is under the table as
sentences: when it switches between attacking and defending, and when it falls back.

**Orange lines** at the bottom are things that are allowed but often not meant, such as a
squad that uses a group with no positions in it. The squad's name is orange too.

While the tab is open, firing positions in the level take the colors of their letters. The
chosen squad's are bright and the rest are faint. Point at a letter to see only its group.

Everything can be done from *Add* in Contents as well. With an encounter or squad chosen in
the tab or in Contents, Properties shows all of its settings. Starting locations with nobody on them, and move positions, are marked in
light blue.

## The script

The Script tab shows the level's [RingScript](ringscript.md). It is only for reading: write
it in the text editor you like. **Open in editor** opens the file. The first time, Windows asks
which program to use for `.rsc` files. A level with no script has a button that starts one.

- **Save the file, and it loads.** Within about a second it is in the level, and the scripts start
  again. The level is saved with it. If the level has other unsaved changes the script becomes one
  more of them instead, so it can name something you have only just placed.
- **A mistake does no harm.** The line is marked, and *Problems* has it too: click it there to go to
  the line. Until it is fixed the last good version goes on running. If the mistake was
  naming something that is not there, placing it is a fix as well.
- **If the file changed while the level was closed,** or belongs to another level it was copied from,
  the tab says that the two differ and has a button to load the file.
- **Underlined names** are things in the level. Click one to select it. *Copy name* does the
  opposite: it copies what a script calls whatever you have selected. Properties lists the lines that
  use it, under *In the script*.
- **Below is every script and what it is doing**: running, asleep and for how long, or waiting and what
  for. The line it is at is lit up. *Run* and *Wake* start the ones that wait to be started.
  Under those is each global, with its value at the moment.

## Overlays

Builder can draw what actors are thinking over the level. Each overlay has a checkbox
under *Show...* over the level, and a function for the console and for scripts, named as
in Halo. The selected actor always shows its sight, props and state.

| Checkbox | Function | Draws |
|---|---|---|
| Paths | `ai_render_paths` | Where characters can walk, and where each one is going |
| Sight | `ai_render_vision_cones` | The edge of what each actor can see |
| Props | `ai_render_props` | A line to where each actor thinks its enemies are |
| States | `ai_render_states` | What each actor is doing, above its head, with the vehicle seat it is in or going to, and under that the clip it is playing and the frame it is on. Above each vehicle: who it is open to, its health, and who is in or has claimed each seat |
| Positions | `ai_render_firing_positions` | Every encounter's firing positions, with the letter of their group. Those of the encounter you are working on are always shown |
| Ratings | `ai_render_evaluations` | How much the selected actor likes each firing position |
| Speech | `ai_render_speech` | What each character [says](sound.md), above its head as it says it |

Type `(ai_render_props true)` in the console to turn one on, and `false` to turn it
off. `(ai_render false)` hides them all without changing which are on, as does
**View > Overlays**. These functions only tell Builder what to draw, so a level plays out
the same with or without them.

[Flight hints](navigation.md#flyers) are drawn in yellow, whenever jumps are. Place their
points with *Flight hint point* under *Add* in Contents.

*Ratings* colors the firing positions of the selected actor's encounter by how much it
likes each one right now, with the score beside it. Green is best and red is worst. Gray
ones it may not use: they are in the wrong group, taken, too near a friend or where it
just stood. A white ring marks the one it has picked.

Press Tab to walk around in front of the actors. See [actors](actors.md).

## Editing while it runs

Levels open paused. You always edit an object's **starting place**, which is what
gets saved. If the object exists at that moment, it also jumps there. Everything
else carries on.

- **Reset** puts every object back in its starting place.
- Names shown in gray are part of the level but do not exist right now, usually
  because a script removed them. They can still be edited.
- If an edit removes something the script needs, the scripts stop and the console
  says why. Undo, or fix the script, and they start again.

The console runs [RingScript](ringscript.md) commands on the running
level. They change what is happening now, and are never saved.

The bar at the bottom shows the tick the last [checkpoint](simulation.md) goes back
to, once the level has one. Type `(game_save_totally_unsafe)` to make one and
`(game_revert)` to go back to it. Any edit to the level drops its checkpoints, because
going back would undo the edit in the running level but not in the file.

## How it fits together

| Class | Job |
|---|---|
| `LevelEditor` | Everything Builder can do to a level, with no window involved |
| `RayCaster` | Finds what is under the mouse, using each object's simple shape |
| `PlayerView` | Playing as a biped |
| `World.Edit` | Switches a running world to an edited level |
| `BuilderInterface` | The windows, handles and mouse |
| `SearchText` | What a search box finds |
| `ScriptFollower` | Loads the level's script when its file is saved |
| `HiddenThings` | What is hidden, and finding it again when the level is edited |
| `AssetPictures` | Draws the pictures in Assets |
| `LifeworkerLink` | Opens tags in Lifeworker |
| `TagPropertyGrid`, `FieldFilter` | The form for any tag, and which of its fields to show |
| `TagLabel` | How a tag's name, folder and icon are written |
| `VisitHistory` | Lifeworker's Back and Forward |
| `ScriptWords` | Splits a script into words to color |
| `PanelLayout` | Where the panels are, and remembering it. ImGui does the docking |
| `Theme`, `Icons` | The colors, spacing, letters and icons of every editor window |
| `Display` | Keeps text sharp on a display that Windows scales up |

## How it looks

Builder and Lifeworker share one look, set in `Theme`. Panels are dark, places to type are
darker, buttons are lighter, and amber marks what is chosen or switched on. Use its colors
instead of writing new ones.

The letters and icons are fonts that come with Windows, so none are kept here. On a
computer without the icon font, buttons show only their words. The game's own display keeps
its own text size (`Theme.GameTextSize`), so changing how the editors look does not change it.

## Sharp text

On a display set to 150%, say, Windows draws a program small and stretches the picture
unless the program says it handles scaling itself. Builder, Lifeworker and the game all
say so, then draw everything 1.5 times bigger. Sizes in the code are written for 100%
and go through `Ui.Size`.

This follows the main display. On a second display with a different setting, Windows
goes back to stretching.

The arrangement of panels is kept in `%LOCALAPPDATA%\Ring Engine\builder-panels.ini`.
Delete it, or use **View > Reset layout**, to start again.

`World.Edit` is only for editors. After it, a run no longer follows from the level
and the seed, so it cannot be replayed, and earlier checkpoints are refused.
