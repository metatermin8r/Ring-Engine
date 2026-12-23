; Runs the test room. Nothing else in it is scripted.
; After changing this file, run: Tool import-script data/levels/room/room.rsc
; What it puts on the screen is in room.messages, beside it.

; The level is saved as it starts, whatever is going on, so that dying always has somewhere to go back to.
; A second lot waits to be placed on the porch until a player crosses the middle of the room.
(script startup ambush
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

  ; A marker shows where it is, for as long as it is there.
  (hud_set_objective_text take_crate)
  (activate_nav_point_object default (list_get (players) 0) reward 0.8)

  ; Saved again once nobody is after you, however long that takes.
  (game_save_no_timeout))

; Type (back_to_start) in the console to be put back where you began.
(script static void back_to_start
  (object_teleport (list_get (players) 0) room_start)
  (object_set_facing (list_get (players) 0) room_start))
