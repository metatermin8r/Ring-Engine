; Runs the demo level: a lift that never stops. The fighting needs no script.
; After changing this file, run: Tool import-script data/levels/demo.rsc

(global real lift_height 0.5)
(global real lift_speed 0.02)

; The lift goes up and down between 0.5 and 4 meters.
(script continuous run_lift
  (set lift_height (+ lift_height lift_speed))
  (if (or (> lift_height 4) (< lift_height 0.5))
    (set lift_speed (- lift_speed)))
  (object_set_position lift 5.4 lift_height -2.2))

(script static void restack
  (object_create_anew stack_left)
  (object_create_anew stack_right)
  (object_create_anew stack_top))

(script startup demo
  (print "Two sides fight over the yard. Yours starts in the south, and nobody here is scripted."))
