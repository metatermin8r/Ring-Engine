# Encounters and squads

How characters who think for themselves are grouped, where they stand in a fight, what
they do when there is nobody to fight, and what scripts can ask of them. The layout
follows Halo: Combat Evolved.

## The layout

Nobody is placed alone. A level has **encounters**: one fight in one place.

```
scenario
└── encounters                  "yard"
    ├── squads                  "gate", "patrol"
    │   ├── starting locations  where each member appears
    │   └── move positions      a patrol route
    ├── platoons                squads that fall back or change together
    └── firing positions        places to stand, each in a group from A to Z
```

A squad does not own firing positions. It names the **groups** it may use, with
separate sets for attacking, defending, searching and guarding. Moving a fight forward
or back is then a matter of switching sets.

## Settings

**Encounter**

| Setting | Meaning |
|---|---|
| `name` | What scripts call it |
| `team_index` | Whose side everyone in it is on. `none` leaves each on their biped's own side. |
| `flags` | `not_initially_created` waits for a script to place it. `initially_blind`, `initially_deaf` and `initially_braindead` start it that way. `respawn_enabled` tops up its squads. |
| `search_behavior` | `normal`, `never`, or `tenacious`, which searches three times as long |
| `squads` | Up to 32 |
| `platoons` | Up to 32. See below. |
| `firing_positions` | Up to 256. Each has a `position` on the ground and a `group_index` from `a` to `z`. |

**Squad**

| Setting | Meaning |
|---|---|
| `name` | Optional. Scripts write `yard/gate`. |
| `actor_type` | Which entry in the level's actor palette they are |
| `count` | How many to place. They take the starting locations in order, and share them if there are too few. |
| `initial_state` | What they do when placed |
| `return_state` | What they do once they have lost track of every enemy |
| `flags` | `never_search` |
| `platoon`, `maneuver_to_squad` | The platoon it is in, and the squad its actors move into when that platoon maneuvers |
| `respawn_min_actors`, `respawn_max_actors`, `respawn_total`, `respawn_delay` | Topping it up. See below. |
| `attacking`, `attacking_search`, `attacking_guard` | The groups of firing positions to fight from, look from and guard at |
| `defending`, `defending_search`, `defending_guard` | The same, once a script has told the squad to defend |
| `starting_locations` | `position`, `facing`, and an `actor_type` for one who differs from the rest |
| `move_positions` | `position`, `facing`, `weight`, and how long to stay (`time`) |

If `count` is more than there are starting locations, the locations are used again, as in
Halo. Two actors cannot start in the same spot, so each extra one starts 0.9 m further to
the side.

## States

What a squad's actors do with nobody to fight.

| State | What they do |
|---|---|
| `none` | Stand where they are, looking around now and then. As a return state: carry on as before the fight. |
| `alert` | Stand where they are, on guard and facing forward |
| `moving_loop` | Walk the move positions in order, then start again |
| `moving_loop_back_and_forth` | Walk them in order, then back the way they came |
| `moving_loop_randomly` | Walk to any move position but the one they are at |
| `moving_randomly` | Walk to any move position, which may be the same one |
| `moving_repeat_same_position` | Pick one, and go back to it whenever they have left |
| `guarding` | Pick the nearest free guard position, and stay there on guard |
| `guarding_at_guard_position` | Move from one guard position to another |
| `searching` | Move from one search position to another |
| `fleeing` | Run from one firing position to another, of any group the squad names |

After a fight, an actor stays wherever it ended up unless its state sends it somewhere.
To make a guard go back to its place, give its squad one move position there and a
`return_state` of `moving_repeat_same_position`. The demo level's `gate` squad does this.

## Platoons

A platoon is a group of squads that change together as the fight goes. It has two
conditions, and each can come true once.

| Setting | Meaning |
|---|---|
| `name` | Optional. Scripts write `yard/front`, the same way as a squad. |
| `flags` | `start_in_defending_state`, and `flee_when_maneuvering` |
| `change_attacking_defending_state_when` | When this comes true, a platoon's squads switch between attacking and defending |
| `happens_to` | The platoon that switches. -1 for this one. |
| `maneuver_when` | When this comes true, a platoon's actors move into the squads theirs name in `maneuver_to_squad` |
| `maneuver_happens_to` | The platoon that maneuvers. -1 for this one. |

| Condition | True when |
|---|---|
| `never` | Never |
| `strength75`, `strength50`, `strength25` | That share of its health is left, or less, with the dead counting as none |
| `anybody_dead` | One of those placed has died |
| `dead25`, `dead50`, `dead75` | That share of those placed has died, or more |
| `all_but_one_dead`, `all_dead` | One is left, or none |

With `flee_when_maneuvering`, the actors run to their new squad without stopping to
fight. In the demo level, the guards' `front` platoon switches to defending when a quarter
of it is dead, and runs to the `rear` squad behind the north wall at half.

## Topping up

With `respawn_enabled` on its encounter, a squad that has fewer than `respawn_min_actors`
alive waits for its `respawn_delay`, then places enough to have `respawn_max_actors`. It
stops once it has placed `respawn_total` this way. 0 means no limit.

## Where they stand in a fight

A firing position is somewhere to go to, not a point on the way. Every few seconds in a
fight, an actor scores the ones its squad may use and walks to the best, still shooting.
As documented for Halo, what counts is:

- a clear line of sight to where it **thinks** its enemy is
- being at the distance it likes to fight from
- cover nearby: another position it may use, within 4 m, that the enemy cannot see
- room between it and its friends, and not standing where it has just been
- staying away from grenades
- a short walk

Nobody picks a position that a friend has picked, or one that nobody can walk to. A squad
that names no groups fights from wherever it stands.

**Cover** is a firing position that the enemy cannot see. Nothing extra is placed for it.
An actor in trouble runs to the nearest one, waits for its shield, and comes back out.
If the enemy comes round and sees it there, it gives up hiding and fights.

**Losing them.** With search groups, an actor looks from those positions in turn. Without,
it walks to where it last knew its enemy was, as before.

The settings are on the `actor` and `actor_variant` tags. See [actors](actors.md).

## Scripts

Scripts name a whole encounter, `yard`, or one squad or platoon of it, `yard/gate`.

| Functions | What they do |
|---|---|
| `ai_place` | Places the actors. Doing it again places another lot. |
| `ai_erase`, `ai_erase_all`, `ai_kill` | Remove them without a trace, or kill them |
| `ai_living_count` | How many are alive |
| `ai_living_fraction` | The share of those placed so far that are alive, 0 to 1 |
| `ai_strength` | The health left among those placed so far, 0 to 1 |
| `ai_status` | How far into a fight they are, 0 to 6. See below. |
| `ai_migrate` | Moves actors into another squad, or the first squad of another encounter |
| `ai_attack`, `ai_defend` | Switch squads between their attacking and defending groups. They start out attacking. |
| `ai_maneuver`, `ai_retreat` | Move actors into the squads theirs name to maneuver to. Retreating, they run there. |
| `ai_maneuver_enable` | Lets platoons maneuver by themselves, or stops them |
| `ai_berserk`, `ai_allow_charge` | Make actors [berserk](actors.md), or stop them charging |
| `ai_set_respawn` | Turns topping up on or off for an encounter |
| `ai_dialogue_triggers` | Lets characters [speak](sound.md), or keeps them all quiet |
| `ai_set_blind`, `ai_set_deaf`, `ai_braindead` | Turn sight, hearing and thinking off and on |
| `ai_grenades` | Lets every actor throw grenades, or stops them all |
| `ai_magically_see_players`, `ai_magically_see_encounter` | Tell them where an enemy is |
| `ai_renew` | Gives back health, shields and grenades |
| `ai_teleport_to_starting_location` | Puts them back where their squad starts |

`ai_status` gives the highest of these among the actors asked about:

| Value | Meaning |
|---|---|
| 0 | None are alive and awake |
| 1 | They suspect nothing |
| 2 | On guard |
| 3 | Looking for someone |
| 4 | Sure someone is there, without seeing them |
| 5 | Can see an enemy |
| 6 | Fighting |

An actor in a squad has no name of its own, so `object_...` and `biped_...` functions
cannot pick one out. A script can bring a squad back like this, though topping up does it
with no script at all:

```
(script continuous watch_gate
  (sleep_until (= (ai_living_count yard/gate) 0) 10)
  (sleep (seconds 4))
  (ai_place yard/gate))
```

## In Builder

Encounters are under **AI > Encounters** in the Hierarchy view. *Ratings* in the Tool
window colors each firing position by how much the selected actor likes it. See
[Builder](builder.md).

## How it works

| Piece | Job |
|---|---|
| `Level.Encounters` | The squads of each encounter, and which placements are their members |
| `Squads` | Who belongs where, patrols, and everything scripts ask for |
| `Positions` | Scores firing positions, walks actors to them, and sends them to cover |
| `ActorVerbs` | The script functions |
| `ActorData` | Which squad an actor is in, its state, and where it is on its patrol |
| `SquadData` | How many each squad has placed, and whether it is defending, in the state block |
| `PlatoonData` | Which of a platoon's conditions have come true |

Limits: 64 encounters, each with up to 32 squads, 32 platoons and 256 firing positions; 32
starting locations in a squad; and 64 actors and bipeds alive at once. Each encounter
looks at its platoons and squads six times a second.

Scoring a position means checking the view from every one of them, so at most three
actors pick in any one tick, and the rest wait their turn. With 62 actors and 512
positions, a tick took 0.6 ms on average and 1.9 ms at worst.

Levels saved before encounters placed each actor on its own. They still load: each actor
becomes a squad of one in an encounter called `actors`. Scripts that used their names need
changing by hand.

## How this compares with Halo

The names follow the [documented](https://github.com/Sigmmma/c20) ones of Halo: Combat
Evolved. Much of what they mean in detail is our reading:

- **States.** The documentation explains most of them in a line each, and ours follow
  those. What the five moving ones do differently, it does not say.
- **Platoon conditions** are written `strength75` and `dead25` here. Halo writes
  `75_strength` and `25_dead`.
- **`count` and `insane_count`.** As in Halo, a squad has one number for easy and normal
  and one for impossible, and hard places halfway between, rounded up. Halo calls them
  the normal and insane counts. Ours leaves `insane_count` at -1 to mean the same at
  every difficulty. The extra ones share the starting locations, a step to the side.
- **`ai_strength` and `ai_living_fraction`** count everyone placed so far, so they fall as
  members die.
- **`tenacious`** searching is three times as long. Halo does not say how much.
- **`ai_migrate`** to a whole encounter joins its first squad.
- **How positions are scored.** Halo's documentation lists what counts, but not by how
  much. Seeing the enemy counts for most here, then the distance.
- **Cover.** The documentation names the settings without explaining them. That an actor
  hides at a firing position, and decides once each time it gets into trouble, is ours.
- **`ai_retreat`** is `ai_maneuver` at a run. The documentation gives both the same line.
- **Topping up.** The documentation names the four settings and nothing more.

| Not here yet | Waiting for |
|---|---|
| Following the player from position to position | Allies worth following |
| The `sleeping` state: woken only by a sound or a touch, not by sight | To do, next time encounters are worked on |
| `squad_delay_time`, and Halo's squad timer flags: start the timer at once, wait for a script to release the squad, or see the player when it runs out | To do, next time encounters are worked on. What a held squad does is our reading. |
| Command lists | A need for them |
| `major_upgrade` | Ranks worth upgrading to |
