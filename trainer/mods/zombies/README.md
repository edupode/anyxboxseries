# Zombies (mod for Julia's Trainer Mod Loader)

*By edupode. Needs a game test by edupode: nothing here has run in the game yet.*

Survive. The city's own people are zombies: they shamble, they bleed, and they come for you when they **hear** you.
Keep quiet and you can walk past them; sprint, shoot or drive fast and the whole street turns.

## Design

- **Who turns.** Every ambient person (not a mission's, not the player) within 120 m, once: a drunk shamble
  (`_SET_PED_DRUNKNESS`, `SET_PED_MOVE_RATE_OVERRIDE` at 0.7), blood (`APPLY_PED_DAMAGE_PACK`, the packs in the ini),
  no fleeing, fighting unarmed (`SET_PED_COMBAT_ATTRIBUTES` 46 and 5, as the trainer's "people attack").
- **What they notice.** They hear more than they see. Each check the player makes a noise radius: still or
  walking 4 m, running 12 m, sprinting 20 m, shooting 60 m, the horn 40 m, driving 10 m plus 1.5 m per m/s (at most 50 m). A zombie
  inside that radius, or inside 6 m whatever you do, is alerted and attacks (`TASK_COMBAT_PED`). An alerted zombie
  gives up beyond 80 m and wanders again (`TASK_WANDER_STANDARD`).
- **Broken roads.** Moving ambient cars near you break down where they are: engine dead, undriveable, doors
  hanging, a tyre burst, dirty (`SET_VEHICLE_ENGINE_HEALTH` 0 and the rest), so highways fill with stopped wrecks.
  New traffic is thinned (vehicle density 0.25) so the roads stay still.
- **Darker.** The weather is held at FOGGY (the trainer's own weather hold, which survives the game's weather bug),
  far city lights go dark (`_DISABLE_FAR_ARTIFICIAL_LIGHTS`), and an optional timecycle modifier can be named.
- **Cost.** People are checked four times a second, at most 48 at a time, nearest first; each person and car is set
  up once.

## zombies.ini (beside zombies.dll, optional)

```ini
# every line is optional; these are the defaults
weather = FOGGY          ; or OVERCAST, RAIN, THUNDER, SMOG, CLEAR... ("none" leaves the weather alone)
blackout = on            ; far city lights off
timecycle =              ; a timecycle modifier name, if you know one for this game
timecycle_strength = 0.8
shamble = 0.7            ; how fast zombies walk (1 is normal)
hearing = 1.0            ; multiplies every noise radius
sight = 6                ; metres: closer than this they notice you anyway
broken_cars = on
traffic = 0.25           ; how much new traffic (1 is normal)
blood = BigHitByVehicle, SCR_Torture, Explosion_Med
horn_input = INPUT_VEH_HORN ; the input action read as the horn ("none": the horn makes no noise)
```

## What still needs checking in the game

The natives come from the ScriptHook VI table for this exe and are checked at start (a handler that is not the
native's own is left out and logged). Not known yet: whether this game has the GTA V blood pack names, whether its horn action is still called
`INPUT_VEH_HORN` (`IS_CONTROL_PRESSED` takes the action's hash here), whether
`_DISABLE_FAR_ARTIFICIAL_LIGHTS` is the blackout it was in GTA V, and how many zombies stay smooth on a small card.
