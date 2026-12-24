; Runs the yard, a level to drive and fight in.
; After changing this file, run: Tool import-script data/levels/yard.rsc levels/yard

; Your two friends may ride with you: they get in once you are driving, one at the gun and
; one beside you, and out when you get out. Two more take the second buggy, one to drive
; the rounds their squad is given and one at its gun.
; Once you are driving, raiders turn up on the platform across the yard.
(script startup yard
  (ai_vehicle_enterable_distance buggy 20)
  (ai_vehicle_enterable_actors buggy crew)
  (ai_go_to_vehicle patrol patrol_buggy "driver")
  (ai_go_to_vehicle patrol patrol_buggy "gunner")
  (sleep_until (vehicle_test_seat_list buggy "driver" (players)) 15)
  (ai_place raiders))

; Type (everyone_out) in the console to empty both buggies.
(script static void everyone_out
  (ai_exit_vehicle crew)
  (ai_exit_vehicle patrol)
  (vehicle_unload buggy ""))
