# Phase 7: pathfinding determinism spike

**Result (2026-12-17): DotRecast passes, if we use only part of it.** Use it to bake the
navigation mesh and to ask simple questions about it. Write our own path search, corner
finder and crowd avoidance.

This is throwaway code. It is not in `src/RingEngine.slnx` and CI does not run it.

```
dotnet run -c Release --project spikes/pathfinding-determinism
```

## What was tested

DotRecast 2026.3.1, a C# version of Recast and Detour under the zlib licence. 64 walkers
the size of the trooper cross an 80 m level for 10,000 ticks, around blocks, up ramps and
over jump links. Only the walkers are saved (224 bytes each), never anything from the
library. Runs match only if the baked mesh, 20,000 mixed searches and every walker's exact
state on every tick from 5,000 to 10,000 all agree.

| Check | Result |
|---|---|
| B: snapshot at tick 5,000 and keep going | Matches A |
| C: fresh process, baked mesh loaded from a file, restore, run to 10,000 | Matches A |
| D: run to 10,000, rewind in place, run again | Matches A |
| A across 20 process launches | All identical |
| Each search on a new query object, or all in reverse order | Same answers |
| A with the CPU's AVX2, or all special instructions, turned off | Matches A |
| Control: nudge one walker by 0.00001 m after restoring | Differs, as it should |

## What to use, and what to avoid

| Part | Use it? | Why |
|---|---|---|
| Baking | Yes, on one thread | With 8 threads the tiles come back in a different order every time, which changes the answers |
| Nearest place, height, ray cast, distance to wall | Yes | Repeatable, and allocate nothing |
| `FindPath` | No | Slow on big levels, and allocates as it meets bigger searches |
| `FindStraightPath` | No | Sometimes sends people through walls. See below. |
| `MoveAlongSurface` | No | Allocates on every call. Jolt moves our bipeds, so we do not need it. |
| Searches spread over several ticks (`InitSlicedFindPath`) | No | The half-done search is hidden state, which Law 2 forbids. Judged from its source, not tested. |
| The crowd (`DotRecast.Detour.Crowd`) | No | It remembers more than it lets us save, so it differs after a restore. It also allocates 10 KB per tick. |

`OwnSearch.cs` has the replacements for `FindPath` and `FindStraightPath`, about 150 lines.
Measured on the development PC:

| 400 m level, 11,810 polygons | Library | Ours |
|---|---|---|
| Typical search that finds a way | 0.78 ms | 0.07 ms |
| Worst search that finds a way | 13.5 ms | 0.6 ms |
| Worst search when there is no way | 27 ms | 2.8 ms |
| Memory allocated | 2 MB | None |
| Routes through a block | 8 of 6,860 | 0 of 6,860 |

A whole tick is 16.7 ms. On the 80 m level both are quick, and neither goes through a
block. They always agree on whether there is a way, and route lengths are within 0.2%.

### The routes through walls

Where two tiles meet, each stores the shared corner with its own rounding, so the two
copies can be a few thousandths of a millimetre apart. `FindStraightPath` can take that gap
for a direction, and then draws one straight line to the goal. Ours ignores any edge that
touches the corner it is standing on.

## Worth remembering

- Recast sees blocks as hollow, and would let people stand inside a big one. Each solid
  object's footprint has to be marked as blocked. Our scenery is simple shapes, so that is
  easy.
- A mesh fits one size of character. A much bigger one needs its own.
- .NET's `Vector3.Lerp` rounds differently depending on the CPU. The simulation does not
  use it. Keep it that way if lockstep co-op ever matters.

## Not tested

- Jump links in our own search. The library's handled them, and ours skips them for now.
- Lifts and other moving surfaces, which need navigation of their own.
- Other PCs. Law 3 does not require it, but lockstep co-op would.
