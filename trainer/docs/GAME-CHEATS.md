# The game's own cheats, one by one

*Mapped on 6 December 2026 from the executable alone (no game run). Roadmap item C3.*

The save editor knows the **62 story-mode cheats of the final game** (their unlock and tracker ids, from the
`cheatdata` list of EizoVoid's GTA-VI-61-CheatCodes-Unlocker via Save Garage). The build the edupode engine
runs is older, and its own cheat handler is much smaller:

- **The handler's effect table** (`image+0x63B6D10`, one function per cheat id) has **16 entries**, followed by
  zeros. Ids 0 and 1 point to the same function, which calls a function with the hash `0x31F62FC3` (not named
  yet). Id 5 is a bare `ret` (nothing). So this build has **14 effects**: 0/1 unknown, 2 health, armour, vehicle
  repair and fire out, 3 a wanted star up, 4 a wanted star down, 6 the next weather, 7 to 15 a vehicle each
  (8 models; 7 spawns the same one as 8).
- **None of the 62 ids** (unlock or tracker, as 32-bit values) appears anywhere in the executable. The final
  game's list lives in its data or scripts, not in this build's code. The other 46 cheats cannot be called from
  the game; the trainer does them with its own code, or will.

`trainer gamecheat <n>` (watch file) calls entry `n` of the table directly, as the handler does.

## Status of each of the 62

**Game** = in this build's table (id). **F8** = the trainer already does it. **Close** = F8 does something very
near (said how). **To do** = nothing yet; where it would come from.

| # | Cheat | Status | How |
|---|---|---|---|
| 1 | $250,000 | F8 | Money: add any amount (`trainer money <n>`) |
| 2 | Drunk | F8 | Drunk switch |
| 3 | Raise Heat Level | To do | No "heat" separate from the wanted level found in this build |
| 4 | Raise Wanted Level | Game 3 | Wanted +1, and the wanted level set directly |
| 5 | Super Jump | F8 | Super jump switch |
| 6 | Unlimited Focus | To do | The focus meter is not found yet |
| 7 | No Fall Damage | Close | Invincible plus Never fall over |
| 8 | Parachute | Close | Give weapon, when the game lists a parachute among its weapons |
| 9 | Body Armor | Game 2 | Health cheat: health and armour |
| 10 | Repair Vehicle | Game 2 | Health cheat, and Repair car on its own |
| 11 | Unlimited Nitrous | To do | The vehicle's nitrous is not found yet |
| 12 | Max Ammo | Close | Give all weapons, Infinite ammo |
| 13 | Infinite Ammo | F8 | Infinite ammo switch |
| 14 | No Reload | F8 | Infinite ammo also fills the clip |
| 15 | All Explosive Weapons | Close | Each explosive weapon given by name |
| 16 | Incendiary Ammo | To do | Ammo type natives (C2 console first) |
| 17 | Exploding Bottles | To do | Same |
| 18 | Explosive Shotgun | To do | Same |
| 19 | Hauners H-AT | To do | What it gives is not known in this build |
| 20 | Attack Force | Close | Bodyguards: three armed people join you |
| 21 | Exploding Balls | To do | Not known in this build |
| 22 | Vehicle Force | To do | Not known in this build |
| 23-43 | The 21 vehicles (Interstate Ambulance, Airboat 09, Bravado Banshee, Tuff BMX, Maibatsu Boomazoom, Nagasaki Carbon RS, '65 Vapid Dominator, Progen Emerus, Inflatable Flamingo, MTL Pumper, Vapid Stanier G2 Taxi, Hauners P-996 LAZER, HVY Bulldozer, Lapwing Mallard, Brimstone Golfer, Hauners Rhino Tank, Maibatsu Sanchez, Nagasaki Sea Sparrow, Speeder 700 GT, Truffade Thrax, Western Zombie Bobber) | Close | Spawn any of the 327 vehicles by name, when this build has the model; 8 come from the game's own ids 7 to 15 (which 8: to be seen in a game) |
| 44 | Move Time Forward | Close | Clock to any hour |
| 45 | Pause Time of Day | F8 | Freeze time switch |
| 46 | Cycle Weather | Game 6 | Next weather, and any weather held |
| 47-62 | The 16 screen filters (Golden Hour, Powdered Sugar, Pinhole, Neon Jungle, Yesteryear, Cataclysm, Videotape, Dark Mirror, Migraine, Dollhouse, Bubblegum, Fast Forward, Fisheye, Faded Glory, Pixel Art, Hellscape) | To do | The game's time-cycle modifiers (C1 screen filters); the final game's names may not exist in this build |

**Count:** 4 in the game's table, 6 in F8, 27 close, 25 to do.

## Next

1. Run ids 0 and 1 in a game (`trainer gamecheat 0`), with a picture, and name the eight vehicles of ids 7 to 15.
2. Done (6 Dec 2026): F8's GAME CHEATS line has all 62 names in the game's order (Left/Right, A-Z jumps); Enter
   calls the game's id or the F8 line above, and the ones still to do say why. Each to be seen in a game.
3. The screen filters through C1, then the ammo types and nitrous through the C2 native console.
