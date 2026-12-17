# Open questions

Decisions that are parked or still unmade. When one is settled, amend the
constitution if it needs it, then delete the entry here.

- **Tag editor before a window exists.** Lifeworker (Phase 2) needs a
  window, but the window and renderer are Phase 3 work. Settle before Phase 2.
- **Physics crates in Phase 5.** The Phase 5 demo shows physics crates, but
  physics is integrated in Phase 6. Parked while it is undecided whether the
  project will have videos.
- **Tag edits during a recording.** A saved film only replays correctly against
  the tags it was recorded with. Decide what a live tag edit does to a recording
  in progress. Settle before Phase 9.
- **Physics restore after bodies change.** Phase 0.5 did not cover restoring a
  snapshot when bodies were created or destroyed after it was taken. The same
  bodies, with the same IDs, must exist again first. Test early in Phase 6.
- **Player character and snapshots.** Jolt's `CharacterVirtual` is not part of
  its system snapshot and must be saved separately. Settle when choosing the
  biped controller in Phase 6.
- **Script state joins the state block.** `ScriptState` currently owns the tick
  counter and random numbers, because nothing else needs them yet. In Phase 4
  both move to `GameState`, shared by every system.
- **Console commands and saved films.** A console command can change the
  simulation, so a film has to record it as an input or stop there. Settle
  before Phase 9.
- **v1.0 ratification date.** The constitution's footer still says `[DATE]`.
