; Runs the test room. Nothing else in it is scripted.
; After changing this file, run: Tool import-script data/levels/room/room.rsc
; What it puts on the screen is in room.messages and room.titles, beside it.

; A short look around before the level starts. Enter skips it.
; Everyone stands still until it is over, as a cutscene in the live level needs.
(script static void intro
  (fade_out 0 0 0 0)
  (cinematic_start)
  (cinematic_show_letterbox true)
  (player_enable_input false)
  (ai_braindead room true)
  (ai_braindead friends true)
  (camera_control true)
  (camera_set intro_wide 0)
  (fade_in 0 0 0 45)
  (cinematic_set_title_delayed room_title 0.5)
  (sleep 45)

  ; The script carries on while the camera moves round to face you and your two friends.
  (camera_set intro_friends 150)
  (sleep 90)

  ; They wave. The clip is one of the trooper's, named for no slot, so only a script plays it.
  ; A script waits for a clip as it does for a sound: by sleeping for the ticks it has left.
  (custom_animation_list (ai_actors friends) "objects/characters/trooper/trooper" "wave" true)
  (sleep (unit_get_custom_animation_time (list_get (ai_actors friends) 0)))

  ; A cut to behind you, and then the view is yours.
  (camera_set intro_player 0)
  (sleep 30)
  (camera_control false)
  (cinematic_show_letterbox false)
  (ai_braindead room false)
  (ai_braindead friends false)
  (player_enable_input true)
  (cinematic_stop))

; The level is saved once the look around is over, whatever is going on, so that dying always has somewhere to go back to.
; A second lot waits to be placed on the porch until a player crosses the middle of the room.
(script startup ambush
  (intro)

  ; Your friends keep up with you from here on: through the room, and out to the porch.
  ; Their encounter has a squad for each stretch, which they move into as you go.
  ; The room is small, so they are told to stay closer than the usual six meters.
  (ai_follow_target_players friends)
  (ai_follow_distance friends 3)

  ; One of them says so, and the other agrees. The level sets up who says what: see its conversations.
  ; The script does not wait for them, and whatever starts shooting, they finish what they are saying.
  (ai_conversation ready)
  (game_save_totally_unsafe)
  (hud_set_objective_text clear_room)
  (sleep_until (volume_test_objects middle (players)) 10)
  (print "They heard you. More are coming in from the porch.")
  (hud_set_objective_text reach_porch)
  (ai_place backup))

; A crate that the level does not place by itself appears for whoever gets outside.
(script startup reward_on_the_porch
  (sleep_until (volume_test_objects porch (players)) 10)
  (print "You reached the porch.")
  (object_create reward)

  ; A sound from the crate. The script waits for it to end, as it would for a line of speech.
  (sound_impulse_start "sound/effects/door_open" reward 1)
  (sleep (sound_impulse_time "sound/effects/door_open"))

  ; A voice on the radio, which comes from nowhere. The script waits for it: 6 is finished, and 5 is could not begin.
  (ai_conversation well_done)
  (sleep_until (> (ai_conversation_status well_done) 4) 5)

  ; A marker shows where it is, for as long as it is there.
  (hud_set_objective_text take_crate)
  (activate_nav_point_object default (list_get (players) 0) reward 0.8)

  ; Saved again once nobody is after you, however long that takes.
  (game_save_no_timeout)

  ; Reaching the crate wins the level. The game then starts the level this one names as the next: the yard.
  (sleep_until (volume_test_objects prize (players)) 10)
  (game_won))

; Type (spokesman_here) in the console to bring whichever friend spoke first back to the start. Nobody
; placed in the level is called spokesman: the conversation gives that name to whoever it picks.
(script static void spokesman_here
  (object_teleport spokesman room_start))

; Type (back_to_start) in the console to be put back where you began.
(script static void back_to_start
  (object_teleport (list_get (players) 0) room_start)
  (object_set_facing (list_get (players) 0) room_start))
