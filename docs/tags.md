# Tags and Lifeworker

A tag is one piece of game content: a kind of crate, a level, a set of physics
values. Each is a small JSON file under `/tags`, named like
`objects/crate.scenery`: a path, then the tag's type.

Open the editor with:

```
dotnet run --project src/Lifeworker
```

[Builder](builder.md#changing-what-something-is) also opens it, on the tag you pick there. To
do that yourself, name the folder of tags and then the tags:
`dotnet run --project src/Lifeworker -- tags objects/crate/crate.crate`.

A `model`, an `animation_graph`, a `biped`, a `weapon` or a `device_machine` has a 3D view
beside its form. It shows a character in any clip with a weapon in its hand, a player's
arms as the player sees them, or a door at any position. See [animation](animation.md).
For any other type, the form takes the room.

### Finding a tag

- **Tags**, on the left, lists every tag by its type or by its folder. The last few you
  looked at are at the top. Type in its box to search: `rif bul` finds `rifle_bullet`.
- **Ctrl+P** finds any tag by name. Pick with the arrow keys and Enter.
- **Open**, beside a field that names another tag, goes to that tag. **Alt+Left** and
  **Alt+Right** go back and forward through what you looked at, as in a web browser.
- **What uses this?** lists every tag that refers to the open one, under **Used by**. Click
  one to see the field it does so in.

### Changing a tag

- **Groups.** A tag with many fields has a list of groups beside them, such as *Heat* for a
  weapon, and shows one at a time. The number is how many fields in the group are not at
  their default. A dim group has nothing changed in it, so this tag most likely does not
  use it. A red one has a mistake in it.
- **Changed fields** have an amber dot. The arrow at the end puts the default back.
- **Ctrl+F** finds a field in every group, by its name, its group or its help.
  **Changed** shows only the fields that are not at their default.
- **Help.** Rest the mouse on a field to read what it does, under the form.
- **Difficulties.** Settings that each difficulty has its own value for, as in `globals`,
  are a table with a column for each.
- **Problems** at the bottom checks the open tag as you type. Click one to go to the field.

The panels can be dragged and resized, and stay as you leave them. *View > Reset layout* puts
them back.

Lifeworker keeps up with other programs. About once a second it looks for:

- **Tag files moved, renamed or deleted**, such as in a file manager. See
  [Moving tags](#moving-tags).
- **Tags saved elsewhere**, such as by Tool or Builder. They are read again.
- **Source files written again**, such as by Blender. A `model` or an `animation_graph`
  whose source changed is imported again, as Tool would do it.

What it did is listed under **Output**, at the bottom, and the last of it in the status bar. A tag with unsaved changes is
never touched: Output says so, and **Import again**, above the form, does it once you have
saved. Only tags that are loaded are watched, which means the open ones and whatever
they use.

## Tag types so far

| Type | What it is |
|---|---|
| `scenario` | A level: its physics, what is placed where, and its script |
| `structure` | A level's walls and floors, made by `import-level`. See [levels](levels.md). |
| `sky` | The sun and the light of the sky, which a level's light is baked from, the sky that is seen and the fog. See [levels](levels.md#light) and [sky and fog](levels.md#sky-and-fog). |
| `lightmap` | A level's baked light, made by `generate-lighting`. Never edited by hand. |
| `scenery` | Something that is part of a level and never moves |
| `crate` | A loose object that can be moved around |
| `biped`, `weapon`, `projectile`, `damage_effect`, `effect`, `device_machine` | See [the sandbox](sandbox.md) |
| `material_effects` | What something makes on each kind of surface, such as a biped's footsteps. See [materials](sandbox.md#materials). |
| `decal` | A mark an effect leaves on a surface, such as a bullet hole. See [decals](sandbox.md#decals). |
| `lens_flare` | The glare round a light in the sky. See [sky and fog](levels.md#sky-and-fog). |
| `fog` | Fog under a level plane, such as mist in a hollow. See [sky and fog](levels.md#sky-and-fog). |
| `weather_particle_system` | Rain, snow and the like over a level. See [weather](levels.md#weather). |
| `wind` | A wind that gusts and veers, for a level's weather. See [weather](levels.md#weather). |
| `light` | A light that moves or comes and goes: a flashlight, a lamp, a flash. See [lights that move](levels.md#lights-that-move). |
| `vehicle`, `collision_damage` | Something to drive, and what it does to whoever it runs into. See [vehicles](vehicles.md). |
| `actor`, `actor_variant` | How a character thinks, and its rank. See [actors](actors.md). |
| `navmesh` | Where characters can walk in a level. [Generated](navigation.md), never edited by hand. |
| `physics_settings` | Gravity, friction and similar values for a level |
| `globals` | Values for the whole game: so far, what each difficulty changes, how far a fall hurts, what being run over does, and the kinds of marker scripts can show. See [the sandbox](sandbox.md). |
| `model` | A 3D shape and how its surfaces look, with its bones if it has any, made by importing |
| `animation_graph` | A character's clips, slotted by what it is doing. See [animation](animation.md). |
| `bitmap` | An image, made by importing |
| `sound`, `dialogue` | A sound, and what a character says when. The voices are not kept in the repository: see [sound](sound.md). |

A placed object picks an entry from the level's palette by number. Lifeworker
keeps those numbers right when you move or remove palette entries.

## Importing models and images

Source files go in `/data`. Tool turns them into tags:

```
dotnet run --project src/Tool -- import-model data/objects/crate/crate.glb
dotnet run --project src/Tool -- import-bitmap data/ui/logo.png
```

A weapon has a command of its own, `import-weapon`, which also makes its `weapon` tag
and finds its first-person clips: see [the sandbox](sandbox.md#a-new-weapon).

The tag takes the source file's place in the folders, so the first line writes
`objects/crate/crate.model`, plus a `bitmap` for each image the model uses. For a
file outside `/data`, add a tag name at the end.

- **Formats:** glTF or GLB for models, PNG or TGA for images. One unit is a meter
  and Y is up, which is what Blender's glTF exporter produces by default.
- **Glow.** A material's `emission` is an image of what glows on it, such as lamps and
  screens, and `emission_color` tints it. With no image, the color makes the whole
  material glow. It is added after the light is worked out, so it shows in the dark.
  Both come from glTF's emissive image and color. Nothing casts light on anything else.
- **Importing again** replaces the geometry and pixels, but keeps settings you
  changed by hand, such as a material's color. Add `--fresh` to replace those too.
  In Lifeworker, **Import again** does the same from the source a tag remembers.
- **Characters** keep their skeleton, and their clips are imported separately: see
  [animation](animation.md). Add `--turn` for one that faces +Z, as most programs make them.
- **Not supported yet:** see-through materials. Tool warns when it leaves something out.

To give a level its script, see [RingScript](ringscript.md).

The `model` field of scenery and crates says what they look like. Shape and size are for
collision, and are drawn only if there is no model.

### Moving tags

A tag refers to another by its path, so a tag cannot just be moved: every tag that
refers to it has to change too. Lifeworker does that for you.

**Drag a tag, or a whole folder, onto a folder** in the list on the left, with **By folder**
pressed. Drop it on
*(the top folder)*, which shows while you drag, to put it in `/tags` itself. Lifeworker
asks first, and says how many other tags it will change. Then:

- The file moves, and its data file with it. A folder moves with everything in it.
- Every tag that refers to a moved tag is saved again with the new path.
- A tag that is open stays open, under its new path. Undo still works in it.
- A tag with unsaved changes that the move would write is saved first. The question
  lists them.
- A folder left empty is removed.

**Several at once.** Hold Ctrl and click tags to pick several. Dragging one of them
moves them all.

**Rename.** Right-click a tag or a folder and choose *Rename...*. A tag keeps its
folder and its kind, and a folder keeps its place and everything in it. A rename is a
move, so it is asked about and done in the same way, and everything that refers to
what was renamed is saved again.

**Delete.** Right-click a tag, or one of several picked, and choose *Delete...*.

- A tag that any other tag still refers to cannot be deleted. The question lists what
  uses it: change those first. Several picked together can go together if nothing
  outside them uses any of them.
- Nothing is destroyed. Each file, with its data file, goes to `deleted_tags` beside
  `/tags`, under the path it had, and can be put back by hand. Git ignores that folder.
- One that is open is closed, with whatever was typed in it.

It is all checked before anything is touched. If a file cannot be moved, the ones
already moved are put back, and nothing is changed.

**Moved or renamed outside Lifeworker**, while it is open, a tag is followed the same
way: it stays open under its new path, and the tags that refer to it are saved with it.
Lifeworker knows a move by finding a new file of the same type, size and time of
writing as one that has gone. So move a file and change it in two steps, not one.

**Deleted outside Lifeworker**, an open tag is closed. If it had unsaved changes it
stays open instead, and saving it puts it back. Output names the loaded tags that
still refer to it.

**Scripts.** A level's script names sounds, looping sounds and animation graphs by
path, in quotes. When one of those moves, the path is changed in the level's copy of
the script and in the script's source file under `/data`. If another tag could be
meant by the same words, the script is left alone and Output says so.

A model or an animation graph still knows its source file after a move. **Import
again** writes to wherever the tag now is.

### Data files

Vertices and pixels go in a compressed file beside the tag, such as
`crate.model.data`. Keep the two together: the tag stores the data's hash, and a
missing or mismatched file is an error.

## Seeing a level

```
dotnet run --project src/Game -- levels/demo.scenario
```

Press **F8** in the game to reload every tag from disk and start the level again, so
you can save in Lifeworker and see the change straight away. [Builder](builder.md) does
it by itself, once a second, and without starting the level again. Anything that fails to load is drawn
in bright magenta, and the console says why.

## Adding a field or a type

Tag types are C# classes in `src/Engine.Core/Tags`. To add a field, add a
property:

```csharp
[TagField("How much surfaces grip. 0 is ice.", Min = 0, Max = 2)]
public float Friction { get; private set; } = 0.5f;
```

That is all. Saving, loading, checking and the editor's form all follow from it.

If the tag's other fields are in groups, the new one needs one too: add `Group = "Heat"`, say.
The engine refuses to start with a field left out, since nobody would see it. A group is made
by naming it, and groups are listed in the order they first appear. Only the form uses them,
so they are not in tag files, and moving a field to another group changes nothing else.
Give a type groups once it has more than about 12 fields. A test checks this.

A new type also needs a line in `TagTypes.Engine`.

Fields can be true/false, whole numbers, reals, ranges (from one real to another), text, choices (enums), flags,
three-part vectors, colors, references to other tags, blocks (lists), and one
piece of bulk data per tag.

When you rename or remove a field, raise the version number in `[Tag]`. Put a
renamed field's old name in `OldNames` and old files still load. They are
upgraded the next time they are saved. A number can also become a range: both ends start out
as the old value.

## How tags stay unchanged while the game runs

Law 1 says the simulation never changes a tag.

- **Setters are private.** The engine refuses to start with a tag type that
  breaks this.
- **An edit makes a new copy.** `TagDocument` swaps the copy into the tag's slot.
  References point at the slot, so everything sees the new version.
- **Only editors and importers can do it.** Editing code is in
  `Engine.Core.Tags.Editing`, and a test fails if anything else uses it.

## When a tag is damaged

A file that cannot be read gives an error with its location, and a placeholder
with default values takes its place. Nothing crashes. Lifeworker will not open a
damaged tag, so fix the file in a text editor, then press **Check all tags**.

CI checks every tag in the repository.
