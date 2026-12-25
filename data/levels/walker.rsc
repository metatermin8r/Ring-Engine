; Runs the walker level: a machine big enough to fight on, which walks a path.
; After changing this file, run: Tool import-script data/levels/walker.rsc levels/walker

; You start on its deck with two friends. After a moment it sets off: ahead, round to its
; right, and on, in a minute and a quarter. Enemies wait on the ground along the way.
(script startup walk
  (sleep 120)
  (device_animate_position walker 1 75 5 5 false))
