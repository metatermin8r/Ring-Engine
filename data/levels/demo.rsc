; Shows a level being run by its script: a lift that never stops, and a stack of
; crates that comes apart and puts itself back together in a different order.
; After changing this file, run: Tool import-script data/levels/demo.rsc

(global real lift_height 0.5)
(global real lift_speed 0.02)
(global short rounds 0)

; The lift goes up and down between 0.5 and 3.5 meters.
(script continuous run_lift
  (set lift_height (+ lift_height lift_speed))
  (if (or (> lift_height 3.5) (< lift_height 0.5))
    (set lift_speed (- lift_speed)))
  (object_set_position lift 3.4 lift_height 1.8))

(script static void take_one_away
  (begin_random
    (begin (object_destroy stack_left) (sleep (random_range 10 40)))
    (begin (object_destroy stack_right) (sleep (random_range 10 40)))
    (begin (object_destroy stack_top) (sleep (random_range 10 40)))))

(script static void put_one_back
  (begin_random
    (begin (object_create stack_left) (sleep (random_range 10 40)))
    (begin (object_create stack_right) (sleep (random_range 10 40)))
    (begin (object_create stack_top) (sleep (random_range 10 40)))))

(script continuous shuffle_stack
  (sleep (seconds 2))
  (take_one_away)
  (sleep (seconds 1))
  (put_one_back)
  (set rounds (+ rounds 1)))

(script startup demo
  (print "The demo level is running.")
  (sleep_until (= rounds 3))
  (print "The stack has been rebuilt three times."))
