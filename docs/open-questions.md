# Open questions

Decisions that are parked or still unmade. When one is settled, amend the
constitution if it needs it, then delete the entry here.

- **Tag edits during a recording.** A saved film only replays correctly against
  the tags it was recorded with. Decide what a live tag edit does to a recording
  in progress. Settle before Phase 9.
- **Console commands and saved films.** A console command can change the
  simulation, so a film has to record it as an input or stop there. The same goes
  for possessing a biped and editing in Builder. Settle before Phase 9.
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
- **A basic character with clips.** The developer's own Sentinel character is used to try
  animation, and stays out of the repository: it is not meant to ship with the engine for
  now. The demo's trooper is still a rigid model, so nothing committed moves its limbs
  until a crude test character with clips is made for the repository.
- **Weapons in the hand.** A held weapon is drawn at a fixed place in front of the biped,
  which only roughly meets the hands of a model with bones. It needs a marker on the hand
  bone, and a way to line the weapon up with it, as Halo's grip and hand markers do.
- **v1.0 ratification date.** The constitution's footer still says `[DATE]`.
