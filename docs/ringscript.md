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

Write the script in `/data`, then put it into its level:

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

These are in `ScriptLimits.cs`. They take 198 KB of the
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
