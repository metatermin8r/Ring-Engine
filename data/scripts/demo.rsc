; A tiny mission: hold a landing pad until the dropship arrives.
; Run it with: dotnet run --project src/Tool -- script data/scripts/demo.rsc

(global short waves_left 3)
(global short enemies 0)
(global boolean pad_clear false)

(script static boolean wave_beaten
  (= enemies 0))

(script static void spawn_wave
  (set enemies (random_range 2 5))
  (set waves_left (- waves_left 1))
  (print "Enemies incoming:")
  (inspect enemies))

; Stands in for the player until there is a game to play.
(script continuous defeat_enemies
  (sleep (seconds 1.5))
  (if (> enemies 0)
    (begin
      (set enemies (- enemies 1))
      (print "  Enemy down."))))

(script dormant dropship
  (print "Dropship inbound. Clear the pad!")
  (if (sleep_until pad_clear 15 (seconds 20))
    (print "Dropship has landed. Mission complete.")
    (print "Dropship waved off. Mission failed.")))

(script dormant radio_chatter
  (begin_random
    (begin (print "Radio: Stay sharp.") (sleep (seconds 4)))
    (begin (print "Radio: More contacts on the ridge.") (sleep (seconds 4)))
    (begin (print "Radio: Hold that pad!") (sleep (seconds 4)))))

(script startup mission
  (print "Hold the landing pad.")
  (sleep (seconds 2))
  (wake radio_chatter)
  (spawn_wave)
  (sleep_until (wave_beaten))
  (spawn_wave)
  (sleep_until (wave_beaten))
  (wake dropship)
  (spawn_wave)
  (sleep_until (wave_beaten))
  (set pad_clear true))
