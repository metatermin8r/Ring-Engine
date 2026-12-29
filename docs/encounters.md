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
| `flags` | `not_initially_created` waits for a script to place it. `initially_blind`, `initially_deaf` and `initially_braindead` start it that way. `respawn_enabled` tops up its squads. `three_d_firing_positions` keeps its firing positions where they were put, in the air or not: see [below](#in-the-air). |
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
| `flags` | `never_search`. `start_timer_immediately`, `no_timer_delay_forever` and `magic_sight_after_timer`: see Held back. `automatic_migration`: see Following. |
| `squad_delay_time` | How long the squad is held back once its timer starts. See Held back. |
| `platoon`, `maneuver_to_squad` | The platoon it is in, and the squad its actors move into when that platoon maneuvers |
| `respawn_min_actors`, `respawn_max_actors`, `respawn_total`, `respawn_delay` | Topping it up. See below. |
| `attacking`, `attacking_search`, `attacking_guard` | The groups of firing positions to fight from, look from and guard at |
| `defending`, `defending_search`, `defending_guard` | The same, once a script has told the squad to defend |
| `starting_locations` | `position`, `facing`, and an `actor_type` for one who differs from the rest. As in Halo 2, `initial_weapon` gives whoever starts there another weapon from the level's weapon palette, and `grenade_type` can be `none` for one with no grenades |
| `move_positions` | `position`, `facing`, `weight`, and how long to stay (`time`) |

If `count` is more than there are starting locations, the locations are used again, as in
Halo. Two actors cannot start in the same spot, so each extra one starts 0.9 m further to
the side.

## States

What a squad's actors do with nobody to fight.

| State | What they do |
|---|---|
| `none` | Stand where they are, looking around now and then. As a return state: carry on as before the fight. |
| `sleeping` | Asleep where they are. They see nothing, and only a sound, a touch or being hurt wakes them. Awake, they are `alert`. A character with an `asleep` set of clips plays it, and one without only crouches |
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

## Following

An encounter can keep up with someone: the player, one unit, or other actors. A
[script](#scripts) says whom, with `ai_follow_target_players` and its relatives. As in
Halo, they follow from one firing position to another:

- The firing position nearest whoever they follow says which **group** of positions is
  near them.
- An actor with nobody to fight, further away than the follow distance, walks to the
  nearest position of that group that nobody else has.
- If its own squad does not use that group, it first moves into a squad of the encounter
  that does, and that is flagged `automatic_migration`. So an encounter of friends has a
  squad for each stretch of the level, each with the groups of positions there, and the
  friends move from squad to squad as the player goes.
- With no such squad, it goes as far as its own squad's positions reach, and waits.

The follow distance is 6 m until `ai_follow_distance` says otherwise. One who has moved
up does not move again until its target is 2 m further off than that, which stops it
going back and forth when the target stands at the edge.

An actor that is following does not walk its squad's move positions. In a fight it
fights from its squad's positions as usual, and catches up afterwards.

## Held back

A squad with a `squad_delay_time`, or flagged `no_timer_delay_forever`, starts out held:
its actors neither see nor hear, so they stand where they are with enemies in plain view.

- `ai_timer_start` starts the delay, and the squad is let go when it runs out.
- `start_timer_immediately` starts it as the squad is placed.
- `no_timer_delay_forever` waits for `ai_timer_expire`, which lets any held squad go at once.
- `magic_sight_after_timer` tells the squad where the player is as it is let go.
- Being hurt lets a squad go, whatever its timer says.

## Conversations

A conversation is talk that the level sets up and a script starts: who takes part, and
what each says in turn. They are in the scenario's `ai_conversations`, as in Halo, and are
edited in Lifeworker. A level has up to 128, each with up to 8 participants and 32 lines.

```
(ai_conversation briefing)
(sleep_until (> (ai_conversation_status briefing) 4) 5)
```

**Participants.** When a script asks for a conversation, someone is found for each:

| Field | Meaning |
|---|---|
| `selection_type` | `friendly_actor`: the actor nearest the player who is not the player's enemy. `any_actor`: on any side. `disembodied`: nobody, a voice from nowhere. `radio_unit`: a friendly actor anywhere in the level, heard over a radio. `in_players_vehicle`: a friendly actor riding in the vehicle the player is in. `not_in_a_vehicle`: one on foot. `prefer_sergeant`: a sergeant if one is near, and otherwise anyone. `radio_sergeant`: a friendly sergeant anywhere, heard over a radio. A sergeant is an actor of a kind that some other kind in the level names as its `leader_type` |
| `actor_type` | Only this entry of the actor palette will do. -1 for any |
| `encounter_name` | Only an actor of this encounter will do |
| `use_this_object` | The name of something placed in the level, which takes the part whoever else is about. It need not be a biped. It can also be one of the level's `object_names`: whoever has that name then |
| `set_new_name` | One of the level's `object_names`. Whoever fills this part is called that from then on, so that a script, or a later conversation, can find them |
| `flags` | `optional`: the conversation goes ahead without it, and its lines are left out. `has_alternate`: if nobody is found, the next participant takes its place. `is_alternate`: only takes part when nobody was found for the one before |

Nobody is in two conversations at once, and the player's own biped is never picked.

**Lines** are said in order. A line whose participant is not taking part, or has died,
is left out.

| Field | Meaning |
|---|---|
| `participant` | Who says it, counting the participants from 0 |
| `line_delay_time` | How long to wait after the line before |
| `variants` | Up to six recordings, each with the `variant_number` of the voice it is in. The speaker gets the one that matches its biped's `dialogue_variant_number`, or else the first |
| `addressee`, `addressee_participant` | Whom it is said to: nobody, the player or a participant |
| `flags` | `addressee_look_at_speaker`, `everyone_look_at_speaker`, `everyone_look_at_addressee`: who turns to whom while it is said. `wait_after_until_told_to_advance`: it then waits for `ai_conversation_advance`. `wait_until_speaker_nearby`, `wait_until_everyone_nearby`: see below |

A line lasts as long as its sound, [read from the tag](sound.md), and one with no sound
is over at once. While it is said, nobody taking part says anything of their own.

**The conversation's own settings:**

| Field | Meaning |
|---|---|
| `trigger_distance` | It only begins while those taking part are this near the player. 0 for any distance. Voices from nowhere and radio units do not count |
| `run_to_player_dist` | A line that waits for its speaker, or everyone, to be nearby has them run to within this distance of the player first. They stay there until the conversation is over, then go back to where they belong |
| `flags` | `stop_if_death`, `stop_if_damaged`, `stop_if_visible_enemy`, `stop_if_alerted_to_enemy`: what ends it early, if it happens to anyone taking part. `player_must_be_visible`, `player_must_be_looking`: what it needs to begin. `keep_trying_to_play`: if it cannot begin, it goes on trying. `stop_other_actions`: those taking part stand still for it |

An actor only turns to look, comes nearer or stands still while it has nobody to fight. In
a fight it goes on fighting and says its lines anyway, unless a flag stops the conversation.

`ai_conversation_status` gives Halo's numbers:

| Value | Meaning |
|---|---|
| 0 | Not asked for |
| 1 | Trying to begin |
| 2 | Waiting for someone to come near |
| 3 | Playing |
| 4 | Waiting to be told to go on |
| 5 | Could not begin |
| 6 | Finished |
| 7 | Stopped part way |

In Builder, the *Speech* checkbox writes each line above whoever says it, while you are
not playing.

**Editing them in Builder.** Conversations have their own folder in
Contents. *Conversation*, under *Add* there, makes an empty one with a name of its own, such as
`conversation_1`. Select one to change its name, its settings, who takes part and its
lines in Properties. *Duplicate* and *Delete* work as for anything else.
*Start it* and *Stop it* do what `ai_conversation` and `ai_conversation_stop` would in
the running level, and the console says if it could not begin. A conversation is not
anywhere in the level, so it has no handles and cannot be moved.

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

### In the air

Normally a firing position is somewhere to stand, and one with no ground near it is
never used. An encounter with Halo's `three_d_firing_positions` flag keeps every firing
position exactly where it was put. That is what [flyers](navigation.md#flyers) want.

- Put flyers in an encounter of their own, with the flag. The level warns of a flying
  squad in an encounter without it, as Halo's editor does.
- A firing position's place is where the flyer's feet go. Its middle is half its height
  above that.
- A flyer scores positions as anyone does, but only those it has a clear way to,
  straight or by a flight hint.
- It stays for its actor's `combat_position_time` and then picks again. Halo 3's flyers
  pick again every 6 or 7 seconds.
- Walkers in such an encounter cannot reach positions in the air, and will not try.
- `flight_entries` on the encounter names a flight hint as the way in to a group of
  firing positions, as Halo 2's areas do. A flyer whose straight line to that group is
  blocked comes in by that hint and no other, leaving it at the `point` named, or at
  whichever is best if that is -1. A group with no entry is reached by whichever hint
  is shortest. Edit these in Lifeworker.
- An actor needs `can_shoot_while_flying` on its variant to shoot at all from the air.
  The flag is Halo's.

The yard has three drones to try: type `(drones)`.

## Scripts

Scripts name a whole encounter, `yard`, or one squad or platoon of it, `yard/gate`.

| Functions | What they do |
|---|---|
| `ai_place` | Places the actors. Doing it again places another lot. |
| `ai_erase`, `ai_erase_all`, `ai_kill` | Remove them without a trace, or kill them |
| `ai_kill_silent` | Kills them without a sound, a clip or anyone taking notice: they are simply gone, but count as dead |
| `ai_playfight` | Has an encounter playfight, or fight in earnest again. While it does, nothing its actors do hurts anyone |
| `ai_look_at_object`, `ai_stop_looking` | Has one actor look at an object until told otherwise. Fighting comes first |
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
| `ai_allegiance`, `ai_allegiance_remove` | Join two [sides](actors.md), or part them: `(ai_allegiance enemy outsider)` |
| `ai_allegiance_broken` | Whether a player's kills have set two joined sides fighting |
| `ai_allegiance_break` | Sets them fighting as if by such kills. They forgive in time. From Halo 3 |
| `ai_set_team` | Puts an encounter on another side: `(ai_set_team yard ally)` |
| `ai_follow_target_players`, `ai_follow_target_unit`, `ai_follow_target_ai`, `ai_follow_target_disable` | Whom an encounter keeps up with. See Following |
| `ai_follow_distance` | How far away they may be before they move up, in meters |
| `ai_automatic_migration_target` | Lets followers move into a squad, or stops them |
| `ai_timer_start`, `ai_timer_expire` | Start a held squad's delay, or let it go at once |
| `ai_try_to_fight`, `ai_try_to_fight_player`, `ai_try_to_fight_nothing` | Whom actors go for first, of the enemies they can see: other actors, the player, or whoever is nearest |
| `ai_prefer_target` | Has every enemy of the units in a list go for them first: `(ai_prefer_target (players) true)` |
| `ai_disregard` | Has every actor take no notice of the units in a list |
| `ai_magically_see_unit` | Tells them where one unit is |
| `ai_is_attacking` | Whether any squad named is attacking, and not defending |
| `object_cannot_take_damage`, `object_can_take_damage` | Stop anything hurting the bipeds in a list, or let them be hurt again |
| `ai_cannot_die`, `object_cannot_die` | Make actors, or one biped, able to be hurt but not killed, except by a script. From Halo 2 and 3 |
| `ai_go_to_vehicle`, `ai_exit_vehicle`, `ai_vehicle_enterable_distance` and their relatives | Getting actors into and out of [vehicles](vehicles.md) |
| `ai_conversation` | Starts a [conversation](#conversations). False if it could not begin, unless it keeps trying |
| `ai_conversation_stop` | Stops one that is going or trying to begin |
| `ai_conversation_advance` | Lets one go on past a line that waits to be told |
| `ai_conversation_line` | The line it is on, counting from 0, or 999 if it is not going |
| `ai_conversation_status` | How far it has got: see Conversations |

A side is written as a bare word: `player`, `ally`, `enemy`, `outsider` or `guardian`.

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

## Orders

A script can tell actors what to do, as Halo 2 and 3 do in command scripts. Here they
are ordinary functions that name the actors first, and a script waits for them with
`sleep_until`. An actor works through its orders one after another, up to eight, and
while it has any it does nothing else. The only orders so far are for
[flying](vehicles.md#a-pilot-and-its-orders), and only whoever is flying something takes
them.

| Functions | What they do |
|---|---|
| `(cs_fly_to pilots zone 0)` | Fly to a cutscene flag and stop there, facing the way it does. The number is how many meters off counts as there, or 0 for the vehicle's own `ai_destination_radius` |
| `(cs_fly_by pilots way 6)` | Fly past one without slowing, and go on to the next order |
| `(cs_vehicle_speed pilots 0.5)` | How fast they fly under orders, as a share of what the vehicle can do. Halo 3's |
| `(cs_running pilots)` | True while any of them still has an order |
| `(cs_aborted pilots)` | True if the last order of any of them was given up |
| `(cs_abort_on_damage pilots true)` | Being hurt, or having what they fly hit, ends their orders. Halo's. Off to begin with |
| `(cs_abort_on_alert pilots true)` | Finding someone to fight ends their orders. Halo's. Off to begin with |
| `(cs_stop pilots)` | Takes their orders away |

An order ends one of three ways, as decided: finished, aborted or replaced. It is
aborted, with everything queued behind it, when its actor is no longer flying anything:
it got out, died or was erased, or its ship is a wreck. It is also aborted when it is
hit or alerted, if a script has turned that on. Only a hit from then on counts. An actor
that keeps its seat holds its ship still afterwards. `cs_stop` ends orders as
replaced. Orders are in the state block, so a checkpoint keeps a flight in progress.

Halo's fly functions take a point from a named set of points. Ours take a cutscene
flag, which is a place and a direction already.

## In Builder

The *Squads* tab sets up an encounter: its squads in a table, which groups of positions
each uses, and its platoons. Encounters also have a folder in Contents. *Ratings*, under *Show...* over the level,
colors each firing position by how much the selected actor likes it. See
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
| `Conversations` | Finds who takes part, says the lines in turn, and tells actors where to look |
| `ConversationData` | How far each conversation has got and who is in it, in the state block |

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
- **Ranks.** As in Halo, an `actor_variant` can name its `major_variant`, the next rank
  up, and a squad's `major_upgrade` says how many of it are placed as that: `normal`,
  `few` or `many`, each a chance from the difficulty's row in `globals`, or `none` or
  `all`. An actor placed as the next rank has that rank's body, weapon and mind. Luck
  decides only when the chance is between none and all. No rank in the game names one.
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
- **Following.** The documentation says followers use firing positions with the same
  letter as those near their target, and that squads can be marked as places to migrate
  to. How the two fit together, the 6 m distance and the 2 m margin are ours; the margin
  is after a setting in Halo: Reach.
- **Held squads.** The documentation names the delay and its three flags. That a held
  squad neither sees nor hears, and that being hurt lets it go, is our reading.
- **Betrayal.** Halo keeps a broken state for each allegiance, and players have measured
  how long forgiveness takes. That every kill counts the same, the limit of 2, and that
  a lone kill is forgotten are ours.
- **Conversations.** The block, its fields and the five functions are Halo's. The
  documentation names them and explains almost none, so these are our reading: that of
  several who suit a participant the nearest to the player is taken; that the trigger
  distance is measured from each one taking part; that a line's "nearby" is the
  run-to-player distance; that a dead speaker's lines are left out; what an alternate
  is; and that a radio unit is a friend anywhere, heard as if beside you.
- **Voices.** Halo's line has six sounds and picks one by tables built from the names
  of its own characters. Ours has up to six, each marked with the number of the voice it
  is in, and a biped says which number it is.
- **Sides.** Halo's are named for its own factions. Ours are `player`, `ally`, `enemy`,
  `outsider` and `guardian`, and start with players and allies joined.

| Not here yet | Waiting for |
|---|---|
| Command lists | A need for them |
