; Runs the yard, a level to drive and fight in.
; After changing this file, run: Tool import-script data/levels/yard.rsc levels/yard

; Your two friends may ride with you: they get in once you are driving, one at the gun and
; one beside you, and out when you get out. Two more take the second buggy, one to drive
; the rounds their squad is given and one at its gun.
; Once you are driving, raiders turn up on the platform across the yard.
(script startup yard
  (sound_looping_start "sound/music/yard" none 0.5)
  (ai_vehicle_enterable_distance buggy 20)
  (ai_vehicle_enterable_actors buggy crew)
  (ai_go_to_vehicle patrol patrol_buggy "driver")
  (ai_go_to_vehicle patrol patrol_buggy "gunner")
  (sleep_until (vehicle_test_seat_list buggy "driver" (players)) 15)
  (ai_place raiders))

; The gate behind where you start is worked by the switch beside it: the two share the device group "gate".
; Further along is a lift, worked the same way by the switch at its corner, through the group "lift".
; Stand on the lift to use the switch. A while after it gets to the top, the script below sends it back down.
(script continuous lift_comes_back
  (sleep_until (>= (device_get_position lift) 1) 15)
  (sleep 240)
  (device_group_set lift 0)
  (sleep_until (<= (device_get_position lift) 0) 15))

; Type (quiet) in the console to stop the music, which plays its end.
(script static void quiet
  (sound_looping_stop "sound/music/yard"))

; Type (everyone_out) in the console to empty both buggies.
(script static void everyone_out
  (ai_exit_vehicle crew)
  (ai_exit_vehicle patrol)
  (vehicle_unload buggy ""))
