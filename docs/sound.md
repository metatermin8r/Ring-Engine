# Sound and what characters say

There are two kinds of sound so far. Weapons, shots landing, explosions and footsteps are
heard through the [effects](sandbox.md) they already make. And characters call out as they
fight: on seeing someone, losing them, being hurt, throwing a grenade, running away. Halo
calls those lines dialogue, and so do we. The tags and their fields follow Halo: Combat
Evolved. The words and the sounds are our own.

Footsteps come from a character's clips: see [animation](animation.md). Music and
anything that loops is [further down](#looping-sounds-and-music).

## The tags

| Tag | What it is |
|---|---|
| `sound` | One sound in several versions, called permutations. A different one is heard each time. |
| `effect` | Names a `sound` that is heard where the effect appears |
| `dialogue` | Which sound a character uses in each situation |

A `biped` names its `dialogue`. With none, it says nothing.

The variety comes from the `sound` tag: three recordings of "I see one!" are three
permutations of one sound, not three sounds. Its settings:

| Field | Meaning |
|---|---|
| `minimum_distance` | Inside this, it is heard at full volume |
| `maximum_distance` | Beyond this, it is not heard. Between the two it fades evenly. |
| `random_pitch_bounds` | How much higher or lower it may be played each time |
| `gain` | How loud it is. Each permutation has a `gain` of its own as well. |
| `sound_class` | What kind it is, by Halo's names: `weapon_fire`, `weapon_ready`, `weapon_reload`, `weapon_empty`, `projectile_impact`, `projectile_detonation`, `unit_footsteps`, `device_door` or `unit_dialog` |

## Weapons and effects

In Halo a weapon names effects, not sounds, and a sound is one part of an effect. So here:
an `effect` has a `sound`, and anything that makes an effect is heard. An effect may have
a sound and no particles.

| Heard when | Through |
|---|---|
| A weapon fires | The weapon's `firing_effect` |
| The trigger is pulled with nothing left | Its `empty_effect`. Once for each pull. |
| Reloading starts | Its `reloading_effect` |
| It is swapped to or picked up | Its `ready_effect` |
| A shot lands, or a grenade bounces | The projectile's `impact_effect` |
| Something goes off | The projectile's `detonation_effect` |

A firefight makes far more sounds than anyone could tell apart, so at most 32 play at
once. When there is no room, a new sound takes the place of the quietest one playing if it
is louder. Speech is never cut off for another sound.

These sounds are not what actors hear. That is still set by `firing_noise` and the like,
where the noise is made: see [actors](actors.md).

## The situations

Halo's dialogue tag has 166. We have the 24 that our actors can get into, with Halo's
names. Adding one later changes no existing tag.

| Line | Said when |
|---|---|
| `idle_noncombat`, `idle_combat` | Now and then, when nothing else has been said. The actor tag's `noncombat_idle_speech_time` and `combat_idle_speech_time` say how often. |
| `new_combat_alone` | It sees an enemy and was not already fighting |
| `old_enemy_sighted` | It sees an enemy again after losing them for two seconds or more |
| `surprise` | An enemy turns up inside its `surprise_distance` |
| `lost_contact`, `search_start`, `search_abandon` | It loses its enemy, goes to look, and gives up |
| `pain_body_minor`, `pain_body_major`, `pain_shield` | It is hurt. A hit that takes a quarter of its health is a major one. |
| `death_quiet`, `death_violent` | It dies. Violent is from one blow that would take half its health by itself. |
| `grenade_throwing`, `grenade_sighted` | It throws a grenade, or runs from one |
| `cover`, `hiding_finished` | It goes for cover, and comes back out |
| `advance`, `retreat` | Its squad switches to attacking, or falls back to another squad |
| `flee`, `flee_leader_died` | It panics |
| `berserk` | It goes berserk |
| `killed_enemy`, `friend_died` | It kills an enemy, or sees a friend die |
| `hurt_friend_player` | A player on its side hurts it |
| `friend_killed_by_friendly_player` | A player on its side kills a friend near it |
| `friend_betrayed` | That kill was one too many, and its side turns on the player |
| `forgiven` | Its side has forgiven the player, said by the first of them to see the player again |

Four rules decide who gets to speak:

- **One at a time.** An actor that is speaking is only cut off by something more urgent.
  From least to most: idle talk, a grunt at a small hit, ordinary lines, bad pain and
  surprise, panic and berserk, dying.
- **Not every hit.** After crying out in pain, an actor takes small hits in silence for
  five seconds. Under fire it would otherwise never stop.
- **One says it for all.** When a squad sees the player, one of them calls it out and the
  rest of the encounter stays quiet for a moment. Pain, panic and dying are each actor's own.
- **Bipeds with no mind only cry out as they die.** That includes the player.
- **What did the damage chooses some lines,** as in Halo. Someone hurt or killed by a
  fall says `pain_falling` or `death_falling`, by fire `death_agonizing`, and by a hit
  hard enough to throw them `death_flying`. Whoever killed them says the
  `killed_enemy_` line for it: `bullet`, `energy`, `sniper`, `grenade`, `explosion`,
  `melee`, `flame`, `shotgun`, `vehicle` or `mounted_weapon`. A character with no such
  line says its plain one, so none of them has to be written.
- **Hurting an enemy without killing them** has lines too, as in Halo: `hurt_enemy`,
  and one for each of the same ten kinds of damage, such as `hurt_enemy_bullet`. A
  character with no plain `hurt_enemy` line says nothing, and is not kept from saying
  anything else. Halo's `hurt_enemy_re` and `hurt_enemy_cm` are not here.
- **The player's warning sounds** are five that `globals` name, as Halo's player has:
  one each time their shield is hit, and one going round while it comes back, while it
  is below a quarter, while it is gone, and while their health is below a quarter.
  They come from nowhere in particular and are not part of the level.

## What the level knows about a sound

Effects are objects in the level, so a replay or a checkpoint makes the same sounds at the
same moments. Nothing extra is kept for them.

The simulation also decides who says what and when, and keeps that in the state block, so a
replay or a checkpoint says the same lines at the same moments. Talk never draws on the
level's random numbers.

**A speaker is busy for as long as its line lasts,** as in Halo. The length is read from
the sound's tag, which holds how many samples each version has and how fast they play.
The samples themselves are never read, and nothing that plays them is ever asked. So a
level plays out the same with the sound on, off, or with no sound card at all. A line
whose dialogue has no sound for it counts as a second and a quarter.

Which version is heard follows from the tick and from what made the sound. The level
and whoever plays the sound both work it out the same way, so the level knows which
length to use.

**That makes `sound` and `dialogue` part of the level,** like weapons, and not art like
models. Bringing a line in again at another length makes old checkpoints unusable and
changes how a replay goes.

**The voices are not in the repository,** so a level whose characters speak plays out
differently on a machine that has them than on one that does not. Each is still exactly
repeatable on its own machine.

## Scripts

| Function | What it does |
|---|---|
| `(ai_dialogue_triggers <boolean>)` | Lets characters speak as things happen, or keeps them all quiet |
| `(ai_render_speech <boolean>)` | In Builder, writes each line above whoever says it. Also the *Speech* checkbox. |
| `(sound_enable <boolean>)` | Turns all sound on or off |
| `(sound_set_master_gain <real>)` | Sets how loud everything is, from 0 to 1 |
| `(sound_impulse_start "sound/effects/explosion" crate 1)` | Plays a sound once from an object, or everywhere for `none`, this loud from 0 to 1 |
| `(sound_impulse_time "sound/effects/explosion")` | The ticks it has left to play. 0 if it is not playing |
| `(sound_impulse_stop "sound/effects/explosion")` | Stops it |

`ai_render_speech`, `sound_enable` and `sound_set_master_gain` only tell the front-end
what to do. They change nothing in a level, and a checkpoint does not bring them back.

## Looping sounds and music

A `sound_looping` tag is a sound that goes on until it is stopped: music, or a noise
that fills a place. The shape is Halo's:

| Field | Meaning |
|---|---|
| `start` | Played once as it starts. With none, the loop starts at once |
| `loop` | Goes round for as long as it plays |
| `end` | Played once when it is stopped |
| `alternate_loop`, `alternate_end` | A second loop and end, for a script to change to |
| `gain` | How loud it is, before a script's own scale |

A vehicle's `engine_sound` is one of these, played to a scale from 0 to 1 that is its
speed as a share of its top speed. The `sound` tag of its loop says what the scale
does, by Halo's four fields: `zero_gain_modifier` and `zero_pitch_modifier` at 0, and
`one_gain_modifier` and `one_pitch_modifier` at 1. See
[vehicles](vehicles.md#what-is-heard-and-thrown-up).

| Function | What it does |
|---|---|
| `(sound_looping_start "sound/music/yard" none 0.5)` | Starts one from an object, or everywhere for `none`, this loud |
| `(sound_looping_stop "sound/music/yard")` | Stops it, which plays its end |
| `(sound_looping_set_scale "sound/music/yard" 1)` | Changes how loud it is |
| `(sound_looping_set_alternate "sound/music/yard" true)` | Has it play its alternate loop, or go back |

Like a sound, it is named by its tag's path in quotes without the type, and
`import-script` lists it in the scenario. Up to 8 can be going at once.

**What the level knows** is only what was asked: which, from what, how loud, since
when, and whether on its alternate. Where in its start or loop it has got to belongs
to whoever is playing it and never comes back into the level. So after going back to a
checkpoint, music that was still asked for comes straight in on its loop with no start,
and music that had not been asked for yet is simply not playing.

The yard's music is three stand-in sounds made by `scripts/make-sounds.ps1`.

The three `sound_impulse` functions are Halo's, and they are part of the level. A sound
is named by its tag's path in quotes, without `.sound`. `import-script` checks that each
one exists and lists it in the scenario's `references`, beside any animation graphs it names, which is what loads it with the
level. The time left comes from the tag, so a script can wait for a line to end:

```
(sound_impulse_start "sound/dialog/sergeant/briefing" sergeant 1)
(sleep (sound_impulse_time "sound/dialog/sergeant/briefing"))
```

- Starting a sound that is already playing starts it again. Halo does not say.
- Sixteen can play at once. One more is refused with a message.
- A sound from an actor keeps it from saying anything of its own until it ends, short of
  dying.
- After going back to a checkpoint, a sound that was part way through is not heard
  again, though the level still counts its time.

A line with no sound is shown by its name in brackets, such as `(cover)`, so the overlay
works before anything has been recorded.

## Making the sounds

Source files are WAV, 16-bit, mono or stereo, in `/data`. Files named `flee_1.wav`,
`flee_2.wav` and so on become the permutations of one sound, `flee`.

```
dotnet run --project src/Tool -- import-sound data/sound/dialog/trooper/flee_1.wav
dotnet run --project src/Tool -- import-dialogue data/sound/dialog/trooper
```

The second imports every sound in a folder and writes a `dialogue` tag that uses each
for the line it is named after. Importing again keeps distances and volumes that were set
by hand. Add `--fresh` to replace them.

A `lines.txt` in the folder says what is said in each file, one `name: words` per line.
The words become the permutation's name, which is what the overlay shows.

### The weapon sounds so far

They are made from noise and tones by `scripts/make-sounds.ps1`, by a short recipe for
each: a shot is a burst of noise over a falling thump, an explosion is a longer and duller
one, a footstep is a short dull thud, and a door is a hum that rises or falls. They are
stand-ins, as the capsules were, and they are in the repository.

```
powershell -File scripts/make-sounds.ps1
dotnet run --project src/Tool -- import-sound data/sound/weapons/rifle/fire_1.wav
```

The script always writes the same files, so git shows a change only when a recipe
changes. Import each sound whose files changed.

### The voices so far

The demo's lines are read by Windows' built-in speech, as stand-ins. **The sound is not in
the repository:** only the words are, in each folder's `lines.txt`. Until you make the
sound, the demo is silent, the *Speech* overlay shows names such as `(cover)`, and the
trooper's and sergeant's bipeds each carry a warning that their dialogue has to be made
on this computer. To make it, on Windows:

```
powershell -File scripts/make-speech.ps1 data/sound/dialog/trooper
powershell -File scripts/make-speech.ps1 data/sound/dialog/sergeant
dotnet run --project src/Tool -- import-dialogue data/sound/dialog/trooper
dotnet run --project src/Tool -- import-dialogue data/sound/dialog/sergeant
```

The script reads `lines.txt` and writes a WAV file for each line. The file's `# voice:` and
`# rate:` lines pick the voice and how fast it talks. Git ignores those WAV files and the
tags made from them (see `.gitignore`). To keep recordings of your own in the repository,
take those lines out.

The test room's [conversations](encounters.md#conversations) have their lines in
`data/sound/dialog/room`, made the same way:

```
powershell -File scripts/make-speech.ps1 data/sound/dialog/room
dotnet run --project src/Tool -- import-dialogue data/sound/dialog/room
```

None of those is a line that a dialogue has, so the folder gets sounds and no dialogue
tag. Until they are made the room's conversations are silent and over at once.

Set `RING_SILENT=1` in the environment to keep Builder and the game quiet.

## How it works

`Speech` in `Engine.Core/Actors` holds the rules for who speaks. Other systems call `Say`
when something happens. The lines of one tick sit in the state block until the next tick
starts.

`ScriptSoundSystem` in `Engine.Core/Simulation` keeps which sounds scripts have started
and until when. `Conversations` in `Engine.Core/Actors` keeps which line each
conversation is on, in the same way.

After each tick, `WorldClock` has its `SoundListener` start the sound of every effect that
appeared in that tick, every sound a script asked for and every line a conversation
began, and hands the tick's lines to a `SpeechPlayer`. The listener works
out volume and side from where the camera is, and passes each sound to `SoundPlayer`: the
only code that touches MonoGame's sound.

## How this compares with Halo

- Halo's actors answer each other, and some lines are only said to a friend or about a
  kind of enemy. Ours speak alone.
- Halo's looping sounds also have detail sounds that play now and then over the loop,
  and loops made of several pieces picked by weight. Ours have one start, one loop and
  one end, with one alternate of the last two.
- Halo's units can have several dialogues, picked by a number. Ours have one, and a
  `dialogue_variant_number` on the biped that says which voice it is. A
  [conversation](encounters.md#conversations) line uses it to pick its recording.
- Halo's effects are lists of events with several parts each, and a weapon may name a
  bare sound. Ours have one sound each, and a weapon always names an effect.
- Halo has a sound for a shot passing close by, and for each kind of surface it hits.
- Actors do not hear each other speak. Sounds that actors hear are a separate thing,
  described in [actors](actors.md).
