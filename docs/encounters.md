# Encounters and squads

How characters who think for themselves are grouped, what they do when there is nobody to
fight, and what scripts can ask of them. The layout follows Halo: Combat Evolved.

## The layout

Nobody is placed alone. A level has **encounters**: one fight in one place.

```
scenario
└── encounters                  "yard"
    └── squads                  "gate", "patrol"
        ├── starting locations  where each member appears
        └── move positions      a patrol route
```

Firing positions, which say where to stand in a fight, are the next step.

## Settings

**Encounter**

| Setting | Meaning |
|---|---|
| `name` | What scripts call it |
| `team_index` | Whose side everyone in it is on. `none` leaves each on their biped's own side. |
| `flags` | `not_initially_created` waits for a script to place it. `initially_blind`, `initially_deaf` and `initially_braindead` start it that way. |
| `search_behavior` | `normal`, `never`, or `tenacious`, which searches three times as long |
| `squads` | Up to 32 |

**Squad**

| Setting | Meaning |
|---|---|
| `name` | Optional. Scripts write `yard/gate`. |
| `actor_type` | Which entry in the level's actor palette they are |
| `count` | How many to place. They take the starting locations in order. |
| `initial_state` | What they do when placed |
| `return_state` | What they do once they have lost track of every enemy |
| `flags` | `never_search` |
| `starting_locations` | `position`, `facing`, and an `actor_type` for one who differs from the rest |
| `move_positions` | `position`, `facing`, `weight`, and how long to stay (`time`) |

If `count` is more than there are starting locations, only that many are placed, and the
level gets a warning.

## States

What a squad's actors do with nobody to fight.

| State | What they do |
|---|---|
| `none` | Stand where they are, looking around now and then |
| `alert` | Stand where they are, on guard and facing forward |
| `moving_loop` | Walk the move positions in order, then start again |
| `moving_loop_back_and_forth` | Walk them in order, then back the way they came |
| `moving_loop_randomly` | Walk to any move position but the one they are at |
| `moving_randomly` | Walk to any move position, which may be the same one |
| `moving_repeat_same_position` | Pick one, and go back to it whenever they have left |

After a fight, an actor stays wherever it ended up unless its state sends it somewhere.
To make a guard go back to its place, give its squad one move position there and a
`return_state` of `moving_repeat_same_position`. The demo level's `gate` squad does this.

## Scripts

Scripts name a whole encounter, `yard`, or one squad of it, `yard/gate`.

| Functions | What they do |
|---|---|
| `ai_place` | Places the actors. Doing it again places another lot. |
| `ai_erase`, `ai_erase_all`, `ai_kill` | Remove them without a trace, or kill them |
| `ai_living_count` | How many are alive |
| `ai_living_fraction` | The share of those placed so far that are alive, 0 to 1 |
| `ai_strength` | The health left among those placed so far, 0 to 1 |
| `ai_status` | How far into a fight they are, 0 to 6. See below. |
| `ai_migrate` | Moves actors into another squad, or the first squad of another encounter |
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
cannot pick one out. The demo level brings its guards back like this:

```
(script continuous watch_gate
  (sleep_until (= (ai_living_count yard/gate) 0) 10)
  (sleep (seconds 4))
  (ai_place yard/gate))
```

## In Builder

Encounters are under **AI > Encounters** in the Hierarchy view. See [Builder](builder.md).

## How it works

| Piece | Job |
|---|---|
| `Level.Encounters` | The squads of each encounter, and which placements are their members |
| `Squads` | Who belongs where, patrols, and everything scripts ask for |
| `ActorVerbs` | The script functions |
| `ActorData` | Which squad an actor is in, its state, and where it is on its patrol |
| `SquadData` | How many each squad has placed, in the state block |

Limits: 64 encounters, 32 squads in each, 32 starting locations in a squad, and 64 actors
and bipeds alive at once.

Levels saved before encounters placed each actor on its own. They still load: each actor
becomes a squad of one in an encounter called `actors`. Scripts that used their names need
changing by hand.

## How this compares with Halo

The names follow the [documented](https://github.com/Sigmmma/c20) ones of Halo: Combat
Evolved. Much of what they mean in detail is our reading:

- **States.** The documentation only lists their names.
- **`count`.** Halo has separate numbers for easy and hard. We have no difficulty levels
  yet, so there is one.
- **`ai_strength` and `ai_living_fraction`** count everyone placed so far, so they fall as
  members die.
- **`tenacious`** searching is three times as long. Halo does not say how much.
- **`ai_migrate`** to a whole encounter joins its first squad.

| Not here yet | Waiting for |
|---|---|
| Firing positions, cover, `ai_attack` and `ai_defend` | The next step |
| `guarding` and `searching` states | Firing positions |
| Platoons, respawning squads, squad leaders | The step after that |
| `sleeping` and `fleeing` states, command lists | Animation, sound, or a need for them |
