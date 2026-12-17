# Builder

The level editor. It is the engine with editing panels around it: the level you are
editing is also running.

```
dotnet run --project src/Builder -- levels/demo.scenario
```

## Getting around

Hold the right mouse button in the view to look. While holding it, W A S D move, E
and Q go up and down, and Shift goes faster.

## Editing

- **Place:** pick something under *Place*, then click in the level. It lands on
  whatever you click, or on the ground. Esc stops placing.
- **Select:** click an object, or its name in the list. Double-click a name to go to
  it.
- **Move and rotate:** drag the handles. *Snap* moves in steps of 0.25 m and turns
  in steps of 15°.
- **Exact values:** type them on the right. Hold Ctrl and click a number to type it.

| Key | Does |
|---|---|
| Tab | Play, and go back to editing |
| F5, F6, F7 | Run or pause, run one tick, reset |
| W, E | Move, rotate |
| F | Look at the selected object |
| Ctrl+click | Send the selected biped there |
| Ctrl+D, Delete | Duplicate, delete |
| Ctrl+Z, Ctrl+Y | Undo, redo |
| Ctrl+S | Save |

Nothing is saved until you press Save. To edit what a crate *is*, such as its mass,
use [Lifeworker](tags.md).

## Playing

Press **Tab** to play inside the level you are editing. You become the selected biped,
or the level's player if none is selected. If the player has no biped yet, one is made
where the camera is. Tab or Esc goes back to editing, with the level still running.
The controls are in [the sandbox guide](sandbox.md).

*Player start*, at the top of the list of things to place, marks where the player can
begin. Who the player is comes from the scenario's `player` field, which is set in
Lifeworker.

## Pathfinding

**Generate Pathfinding** works out where characters can walk. The button turns orange when the
level has changed since. Then select a trooper and **Ctrl+click** to send it somewhere.
See [navigation](navigation.md).

## Senses

Place an *actor variant* for a character that thinks for itself. **Show senses** draws what
each one can see, where it thinks its enemies are, and what it is doing. Press Tab to walk
around in front of them. See [actors](actors.md).

## Editing while it runs

Levels open paused. You always edit an object's **starting place**, which is what
gets saved. If the object exists at that moment, it also jumps there. Everything
else carries on.

- **Reset** puts every object back in its starting place.
- Names shown in gray are part of the level but do not exist right now, usually
  because a script removed them. They can still be edited.
- If an edit removes something the script needs, the scripts stop and the console
  says why. Undo, or fix the script, and they start again.

The console at the bottom runs [RingScript](ringscript.md) commands on the running
level. They change what is happening now, and are never saved.

## How it fits together

| Class | Job |
|---|---|
| `LevelEditor` | Everything Builder can do to a level, with no window involved |
| `RayCaster` | Finds what is under the mouse, using each object's simple shape |
| `PlayerView` | Playing as a biped |
| `World.Edit` | Switches a running world to an edited level |
| `BuilderInterface` | The panels, handles and mouse |

`World.Edit` is only for editors. After it, a run no longer follows from the level
and the seed, so it cannot be replayed, and earlier checkpoints are refused.
