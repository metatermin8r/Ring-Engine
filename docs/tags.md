# Tags and Lifeworker

A tag is one piece of game content: a kind of crate, a level, a set of physics
values. Each is a small JSON file under `/tags`, named like
`objects/crate.scenery`: a path, then the tag's type.

Open the editor with:

```
dotnet run --project src/Lifeworker
```

## Tag types so far

| Type | What it is |
|---|---|
| `scenario` | A level: its physics, its palette of scenery, and what is placed where |
| `scenery` | Something that is part of a level and never moves |
| `physics_settings` | Gravity, friction and similar values for a level |

A placed object picks an entry from the level's palette by number. Lifeworker
keeps those numbers right when you move or remove palette entries.

## Adding a field or a type

Tag types are C# classes in `src/Engine.Core/Tags`. To add a field, add a
property:

```csharp
[TagField("How much surfaces grip. 0 is ice.", Min = 0, Max = 2)]
public float Friction { get; private set; } = 0.5f;
```

That is all. Saving, loading, checking and the editor's form all follow from it.
A new type also needs a line in `TagTypes.Engine`.

Fields can be true/false, whole numbers, reals, text, choices (enums), flags,
three-part vectors, colors, references to other tags, and blocks (lists).

When you rename or remove a field, raise the version number in `[Tag]`. Put a
renamed field's old name in `OldNames` and old files still load. They are
upgraded the next time they are saved.

## How tags stay unchanged while the game runs

Law 1 says the simulation never changes a tag.

- **Setters are private.** The engine refuses to start with a tag type that
  breaks this.
- **An edit makes a new copy.** `TagDocument` swaps the copy into the tag's slot.
  References point at the slot, so everything sees the new version.
- **Only editors can do it.** Editing code is in `Engine.Core.Tags.Editing`, and a
  test fails if anything but an editor uses it.

## When a tag is damaged

A file that cannot be read gives an error with its location, and a placeholder
with default values takes its place. Nothing crashes. Lifeworker will not open a
damaged tag, so fix the file in a text editor, then press **Check all tags**.

CI checks every tag in the repository.
