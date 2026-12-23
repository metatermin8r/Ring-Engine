; Runs the test room. Nothing else in it is scripted.
; After changing this file, run: Tool import-script data/levels/room/room.rsc

; The level is saved as it starts, whatever is going on, so that dying always has somewhere to go back to.
; A second lot waits to be placed on the porch until a player crosses the middle of the room.
(script startup ambush
  (game_save_totally_unsafe)
  (sleep_until (volume_test_objects middle (players)) 10)
  (print "They heard you. More are coming in from the porch.")
  (ai_place backup))

; A crate that the level does not place by itself appears for whoever gets outside.
(script startup reward_on_the_porch
  (sleep_until (volume_test_objects porch (players)) 10)
  (print "You reached the porch.")
  (object_create reward)

  ; Saved again once nobody is after you, however long that takes.
  (game_save_no_timeout))

; Type (back_to_start) in the console to be put back where you began.
(script static void back_to_start
  (object_teleport (list_get (players) 0) room_start)
  (object_set_facing (list_get (players) 0) room_start))
