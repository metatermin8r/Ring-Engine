; Runs the demo level: a lift that never stops, and two guards who come back.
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

; Places each squad again a few seconds after its guard is knocked out.
; The patrol itself needs no script: the squad's move positions say where to walk.
(script continuous watch_gate
  (sleep_until (= (ai_living_count yard/gate) 0) 10)
  (set knocked_out (+ knocked_out 1))
  (sleep (seconds 4))
  (ai_place yard/gate))

(script continuous watch_patrol
  (sleep_until (= (ai_living_count yard/patrol) 0) 10)
  (set knocked_out (+ knocked_out 1))
  (sleep (seconds 4))
  (ai_place yard/patrol))

(script static void restack
  (object_create_anew stack_left)
  (object_create_anew stack_right)
  (object_create_anew stack_top))

(script startup demo
  (print "Two guards. They shoot back, so stay out of sight or shoot first.")
  (sleep_until (>= knocked_out 5))
  (print "Five down. The crates have been stacked again.")
  (restack))
