; Runs the demo level: a lift that never stops, a patrol, and a target range that resets.
; After changing this file, run: Tool import-script data/levels/demo.rsc

(global real lift_height 0.5)
(global real lift_speed 0.02)
(global short knocked_out 0)

; The lift goes up and down between 0.5 and 4 meters.
(script continuous run_lift
  (set lift_height (+ lift_height lift_speed))
  (if (or (> lift_height 4) (< lift_height 0.5))
    (set lift_speed (- lift_speed)))
  (object_set_position lift 5.4 lift_height -2.2))

; Brings the practice troopers back a few seconds after they are knocked out.
(script continuous watch_left
  (sleep_until (= (object_health dummy_left) 0) 10)
  (set knocked_out (+ knocked_out 1))
  (sleep (seconds 4))
  (object_create dummy_left))

(script continuous watch_right
  (sleep_until (= (object_health dummy_right) 0) 10)
  (set knocked_out (+ knocked_out 1))
  (sleep (seconds 4))
  (object_create dummy_right))

; The right trooper patrols: up the ramp to the platform, then down over its edge and back.
(script continuous patrol
  (biped_walk_to dummy_right 13 2.5 8)
  (sleep_until (not (biped_is_walking dummy_right)) 10)
  (sleep (seconds 2))
  (biped_walk_to dummy_right 3.5 0 -8)
  (sleep_until (not (biped_is_walking dummy_right)) 10)
  (sleep (seconds 2)))

(script static void restack
  (object_create_anew stack_left)
  (object_create_anew stack_right)
  (object_create_anew stack_top))

(script startup demo
  (print "One trooper waits by the crates, and another patrols. They will not shoot back.")
  (sleep_until (>= knocked_out 5))
  (print "Five down. The crates have been stacked again.")
  (restack))
