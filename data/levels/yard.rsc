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

  ; Whoever is riding with you says so. The conversation asks for someone in the player's vehicle, so it
  ; waits until one of your friends has got in, and gives up after ten seconds if neither has.
  (sleep_until (ai_conversation ride) 15 300)
  (ai_place raiders))

; The gate behind where you start leads into a walled pen, and is worked by the switch on either side of
; it: the three share the device group "gate". Nobody plans a way through it while it is shut, so a friend
; who has to get in goes to the switch first. Type (pen) in the console, once the level is running, to
; send one in. Or go in yourself and shut it behind you: your friends follow.
; Further along is a lift up to a lookout, worked the same way by the switch at its corner, through the
; group "lift". Stand on the lift to use the switch. It goes back down by itself four seconds after it
; gets to the top, which is its tag's doing, and there is a second switch up there. Your friends keep up
; with you, so they come up by the lift when you are on the lookout, and press its switches themselves.
; Type (up) or (down) in the console, once the level is running, to send one of them.
; In the far corner from where you start is a dropship. Get in at its nose and fly it: W and S forwards and
; back, A and D sideways, Space up, Left Ctrl down, and it turns to where you look. R opens and shuts its
; ramp. Its bay carries whoever stands in it.
;
; Under its nose is a gun, worked from a seat inside: get in on the right of its nose to man it.
;
; Type (wake drop) in the console, once, to have a pilot fly it in with four troopers: it comes over the
; yard, lands in the open, lets them out down the ramp, shuts up and goes home. A gunner rides with it and
; shoots at whatever enemies it can see on the way: type (drones) first to give it some. The pilot goes
; round another vehicle in its way. Being shot at does not put it off, because the script does not say so:
; (cs_abort_on_damage pilots true) would.
(script dormant drop
  (ai_place pilots)
  (ai_place gunners)
  (ai_place reinforcements)
  (vehicle_load_magic transport "pilot" (ai_actors pilots))
  (vehicle_load_magic transport "gunner" (ai_actors gunners))
  (vehicle_load_magic transport "passenger" (ai_actors reinforcements))
  (cs_fly_by pilots drop_up 6)
  (cs_fly_to pilots drop_zone 0)
  (sleep_until (not (cs_running pilots)) 15)
  (unit_open transport)
  (sleep 110)
  (vehicle_unload transport "passenger")
  (sleep 60)
  (unit_close transport)
  (cs_fly_by pilots drop_up 6)
  (cs_fly_to pilots drop_home 0)
  (sleep_until (not (cs_running pilots)) 15)
  (vehicle_unload transport "gunner")
  (vehicle_unload transport "pilot"))

; Type (wake replay) in the console, once, to see the dropship flown by a recording instead of a pilot:
; thirteen seconds of someone at its controls, made in Builder with F9. Nobody is in it. It is put
; where the recording began, does what was done then, and is left hanging where it ends with its ramp
; down. Type (recording_kill transport) to let it go.
(script dormant replay
  (recording_place transport fly_in)
  (recording_play_and_hover transport fly_in)
  (sleep_until (= (recording_time transport) 0) 15)
  (unit_open transport))

; Type (drones) in the console to bring three flying drones in from behind the wall at the far end. They
; start low, where the wall is between them and everywhere they want to be, so they come over it by the
; flight hint drawn there, and then fight from firing positions in the air.
(script static void drones
  (ai_place drones))

; These three send a friend somewhere. They stop your friends keeping up with you first, or the friend
; would come straight back. Type (follow) to have them keep up again.
(script static void pen
  (ai_follow_target_disable crew)
  (biped_walk_to (list_get (ai_actors crew) 1) -3 0 27))

(script static void up
  (ai_follow_target_disable crew)
  (biped_walk_to (list_get (ai_actors crew) 0) -19 4.3 21))

(script static void down
  (ai_follow_target_disable crew)
  (biped_walk_to (list_get (ai_actors crew) 0) -6 0 20))

(script static void follow
  (ai_follow_target_players crew))

; The orange ground past the pillars is lava. Nothing about the ground itself hurts: this does, as Halo's
; scripts do it. Four times a second, whoever and whatever has its middle in the volume over the lava takes
; the damage effect. The pale ground by the start is ice and the yellow ground across the yard is sand,
; and those need no script: the globals say how each holds a vehicle.
(script continuous lava
  (damage_objects "globals/lava" (volume_return_objects lava))
  (sleep 15))

; Type (sleepers) in the console for two enemies asleep in the west of the yard. They see nothing,
; and only a sound or a touch wakes them. Once they have lost you, they go back to sleep.
; Everyone else is taken away first: the yard's own fight is within their hearing, and would wake them.
(script static void sleepers
  (ai_erase_all)
  (ai_place sleepers))

; Type (quiet) in the console to stop the music, which plays its end.
(script static void quiet
  (sound_looping_stop "sound/music/yard"))

; Type (everyone_out) in the console to empty both buggies.
(script static void everyone_out
  (ai_exit_vehicle crew)
  (ai_exit_vehicle patrol)
  (vehicle_unload buggy ""))

; Type (bang) in the console for an explosion a little way in front of where you start. It is only
; seen and heard, and hurts nobody. It leaves its scorch on the floor.
(script static void bang
  (effect_new "effects/explosion" blast))
