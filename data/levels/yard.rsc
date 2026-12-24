; Runs the yard, a level to drive and fight in.
; After changing this file, run: Tool import-script data/levels/yard.rsc levels/yard

; Your two friends may ride with you: they get in once you are driving, one at the gun and
; one beside you, and out when you get out. Two more take the second buggy, one to drive
; the rounds their squad is given and one at its gun.
; Once you are driving, raiders turn up on the platform across the yard.
(script startup yard
  (sound_looping_start "sound/music/yard" none 0.5)
  (ai_follow_target_players crew)
  (ai_vehicle_enterable_distance buggy 20)
  (ai_vehicle_enterable_actors buggy crew)
  (ai_go_to_vehicle patrol patrol_buggy "driver")
  (ai_go_to_vehicle patrol patrol_buggy "gunner")
  (sleep_until (vehicle_test_seat_list buggy "driver" (players)) 15)
  (ai_place raiders))

; The gate behind where you start is worked by the switch beside it: the two share the device group "gate".
; Further along is a lift up to a lookout, worked the same way by the switch at its corner, through the
; group "lift". Stand on the lift to use the switch. It goes back down by itself four seconds after it
; gets to the top, which is its tag's doing, and there is a second switch up there. Your friends keep up
; with you, so they come up by the lift when you are on the lookout, and press its switches themselves.
; Type (up) or (down) in the console to send one of them.
(script static void up
  (biped_walk_to (list_get (ai_actors crew) 0) -19 4.3 21))

(script static void down
  (biped_walk_to (list_get (ai_actors crew) 0) -6 0 20))

; Type (quiet) in the console to stop the music, which plays its end.
(script static void quiet
  (sound_looping_stop "sound/music/yard"))

; Type (everyone_out) in the console to empty both buggies.
(script static void everyone_out
  (ai_exit_vehicle crew)
  (ai_exit_vehicle patrol)
  (vehicle_unload buggy ""))
