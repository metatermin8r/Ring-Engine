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
- **Review of the senses.** Made without the developer: the five sides and who is whose enemy,
  how far each loudness carries, and the numbers on the trooper's actor tag.
- **Review of fighting.** The trooper's numbers were tuned by measuring how long one guard takes to
  kill a player, and nobody has judged them by hand. Actors never run out of ammunition.
- **Review of encounters.** What each squad state does, and how `ai_strength`,
  `ai_living_fraction`, `ai_status`, `ai_migrate` and `tenacious` searching work, are our
  reading of names that Halo's documentation does not explain. Actors in squads have no
  names of their own, so scripts cannot pick one out.
- **Review of firing positions and cover.** How much each thing counts when a position is
  scored, hiding at firing positions, deciding about cover once per spell of trouble, and
  the two seconds over which damage is added up are ours. Nobody has judged a fight with
  cover by hand. The trooper's values are in `docs/actors.md`.
- **Review of platoons, nerves and tempers.** What sets panic off and how it ends, what
  berserk does without melee, how topping up works, and the trooper's values are ours.
  Nobody has judged the demo's two-sided fight by hand.
- **Review of speech.** Made without the developer: which 24 of Halo's lines we have,
  when each is said, who may cut in on whom, and the words themselves. Nobody has
  listened to a fight.
- **The demo's voices.** They are Windows' built-in speech. The sound is kept out of the
  repo and made on each computer, so a clone is silent until its owner makes it. Check
  Microsoft's terms before the voices are heard in a video, or record over them.
- **Review of weapon sounds.** They are made from noise and tones by recipe, and nobody
  has listened to them. How far each carries, the limit of 32 at once, and one sound for
  each effect are ours. Footsteps wait for animation in Phase 8.
- **Review of animation so far.** Made without the developer: the fields of the
  `animation_graph` tag, the six things a biped can be doing, how an empty slot is filled,
  the 72 bones, and the fifth of a second one clip takes to give way to the next.
- **The Sentinel test character.** It is on the developer's computer and ignored by git
  until where it comes from and its licence are settled. Until then the demo's trooper
  stays a rigid model, and nothing committed moves its limbs.
- **v1.0 ratification date.** The constitution's footer still says `[DATE]`.
