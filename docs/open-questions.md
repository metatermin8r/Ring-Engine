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
- **Overlays from the console.** The Phase 7 exit asks for overlays that can be switched
  from the console. They are checkboxes in Builder so far.
- **v1.0 ratification date.** The constitution's footer still says `[DATE]`.
