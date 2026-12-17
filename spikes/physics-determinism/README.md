# Phase 0.5: physics determinism spike

**Result (2026-12-17): Jolt passes.** Its full state can be saved from C#,
restored in a fresh process, and continued with bit-identical results.

This is throwaway code. It is not in `src/RingEngine.slnx` and CI does not run it.

```
dotnet run -c Release --project spikes/physics-determinism
```

## What was tested

200 dynamic crates in a walled arena, 12 joints (point, distance, hinge) and one
kinematic paddle that keeps the pile moving. Each run is 10,000 ticks at 60 Hz.
Runs match only if two hashes agree: Jolt's full saved state at the end, and
every crate's exact motion on every tick from 5,000 to 10,000.

| Check | Result |
|---|---|
| B: snapshot at tick 5,000 and keep going | Matches A |
| C: fresh process, restore, run to 10,000 | Matches A |
| D: run to 10,000, rewind in place, run again | Matches A |
| A across 20 process launches | All identical |
| A with 0, 1 and 8 worker threads instead of 4 | All match |
| C restored with 0 worker threads, snapshot taken with 4 | Matches A |
| Control: nudge one crate by 0.00001 m/s after restoring | Differs, as it should |
| Control: restore positions and velocities only | Differs, as it should |

The last control confirms Law 2: poses and velocities alone are not enough.

Measured on the development PC for this scene: 0.31 ms per tick, 134 KB per
snapshot, about 0.5 ms to save and 0.7 ms to restore.

## Bindings

Chosen: Evergine's, recorded in Part II of the constitution (v1.3).

- **JoltPhysicsSharp 2.30.0** does not expose state save/restore, and neither
  does `joltc`, the native library under it. It would need a native add-on.
- **Evergine.Bindings.JoltPhysics** exposes it, so the spike uses it. Version
  2026.12.13.42 is the last one for .NET 10; later versions need .NET 11. The
  API is raw pointers, so the engine would need a thin wrapper.

## Not tested

- Restoring when bodies were created or destroyed after the snapshot. The engine
  will have to bring back the same bodies, with the same IDs, before restoring.
- Character controllers. Jolt's `CharacterVirtual` is not part of the system
  snapshot and has to be saved separately.
- Other PCs. Law 3 does not require it, but lockstep co-op would.
