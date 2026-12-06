# Cheats (F8)

Every cheat is in the **F8** menu, in the game, on the PC's keyboard.

## Keys

| Key | What it does |
|---|---|
| **F8** | Opens the cheats menu (F8 again or **Esc** closes it). While it is open the game gets no keyboard. |
| **Up / Down** | Picks a line. The menu scrolls when it has more lines than fit. |
| **Enter** | Does the line: switches it on or off, or runs it. |
| **Left / Right** | Switches a line on or off; on RUN SPEED, WANTED LEVEL and SPAWN CAR it changes the value. |
| **0-9** (top row), **.** and **-** | Types a number (a wanted level, a value to search for). The keypad's digits mark problems instead. |

## The trainer (top of the menu)

These call the game's own functions. Their switches are kept in `trainer.txt` in the `mods` folder beside
victory.exe and are on again at the next start (delete the file to start with everything off).

| Line | Keys | What it does |
|---|---|---|
| INVINCIBLE | Enter | No damage of any kind. It also gets you up when downed and fills your health again. Stays on after a death or a character change. |
| INFINITE AMMO | Enter | Shots use no ammunition: no reloading, the reserve never runs out. |
| INFINITE STAMINA | Enter | Sprinting, swimming and climbing never tire you. |
| NEVER WANTED | Enter | Clears the wanted level and the police ignore your crimes. A mission that changes it is undone within half a second. |
| RUN SPEED | Left / Right | 1.0x, 1.25x, 1.5x or 2.0x sprint. |
| HEAL NOW | Enter | Full health at once (and up again when downed). |
| WANTED LEVEL | Left / Right, or type 0-6 + Enter | Left takes a star off, Right adds one; a typed number sets the level, Enter with nothing typed clears it. |
| ALLOW WEAPONS | Enter | Turns the game's weapons switch on where a script turned it off. |
| HEALTH+ARMOUR+CAR (GAME'S) | Enter | The game's own health cheat: health, armour, your vehicle repaired, fire put out. It counts as a cheat used on your profile, as in the game. |
| NEXT WEATHER | Enter | The game's weather cheat: the next weather. |
| SPAWN CAR (GAME'S CHEAT) | Left / Right picks 1-8, Enter | One of the 8 cars of the game's own vehicle cheats appears beside you a moment later. |
| REPAIR MY CAR | Enter | Your vehicle (the one you are in, or the last one) repaired. |

**Limits seen so far:** in Jason's neighbourhood the game itself does not let you hold a weapon ("You can't equip a
weapon while in your neighborhood") and keeps the wanted level at 0; the menu says so. The trainer was tested
at home with one save; outdoors, with Lucia and in later missions it is still to be checked. `VICTORY_TRAINER=0`
turns the trainer off and leaves the game's code untouched.

## New in 0.3.54: weapons, vehicles, teleports, the world, chaos

The menu is in sections now: PLAYER, WEAPONS, VEHICLES, TELEPORT, WORLD, CHAOS. In a list line (a vehicle, a
weapon, a place) **Left/Right** goes one by one, **Page Up/Down** ten at a time and a **letter** jumps to the next
name starting with it. These are not kept for the next start.

| Section | Line | Keys | What it does |
|---|---|---|---|
| PLAYER | NOCLIP (FLY) | Enter, then close F8 | You float and go through walls: **W A S D** move, **Space** up, **Ctrl** down, **Shift** faster. In a vehicle it flies the vehicle. Off, you are put on the ground below. |
| WEAPONS | GIVE ALL WEAPONS | Enter | Every weapon that still fits your slots, one at a time, with 9999 rounds (7 at home in our test). |
| WEAPONS | GIVE WEAPON | Left/Right, letters, Enter | One weapon of the game's whole list, by its name, drawn at once. |
| VEHICLES | SPAWN VEHICLE | Left/Right, letters, Enter | Any vehicle of the game, by its name: it appears beside you a moment later and you are put in it. Get out of your vehicle first. |
| VEHICLES | FLIP MY CAR UPRIGHT | Enter | Back on its wheels. |
| VEHICLES | BOOST MY CAR | Enter | Forward at 160 km/h at once. |
| VEHICLES | VEHICLE TAKES NO DAMAGE | Enter | The vehicle you are in takes no damage. |
| TELEPORT | TO THE MAP WAYPOINT | Enter | To the waypoint you marked on the map (with your vehicle), put on the ground once it has loaded. |
| TELEPORT | 10 M AHEAD | Enter | 10 metres forward, through walls. |
| TELEPORT | SAVE THIS PLACE / GO TO PLACE | Enter; Left/Right, Enter | Saves where you are in `teleports.txt` (mods folder; `name | x y z` a line, you can rename them) and takes you back. |
| WORLD | TIME OF DAY | Left/Right, or type 0-23 + Enter | The clock to that hour. |
| WORLD | FREEZE TIME | Enter | The clock stops. |
| WORLD | WEATHER | Left/Right, Enter | Any of the game's weathers, held until you pick CHANGES BY ITSELF. |
| WORLD | GAME SPEED | Left/Right | 1x, 0.5x, 0.3x, 0.15x (slow motion). |
| CHAOS | ARM EVERYONE AROUND (being tested) | Enter | Each person within 60 m gets one of the game's weapon collections; the weapons arrive a few seconds later. |
| CHAOS | RIOT: EVERYONE FIGHTS (being tested) | Enter | Each person within 60 m fights another one. Arm them first for gunfights. |
| CHAOS | EVERYONE ATTACKS YOU (being tested) | Enter | Each person within 60 m fights you. |
| CHAOS | THROW THE CARS AROUND UP | Enter | The vehicles within 60 m fly up. |
| CHAOS | THROW THE PEOPLE AROUND UP | Enter | The people within 40 m are put 18 m up (they fall). |
| CHAOS | CLEAR THE AREA | Enter | The passers-by and their vehicles within 80 m are removed (not a mission's). |

Not there yet (the game's combat and relationship functions are not mapped yet),
finishing a mission, and money (the game keeps it encoded; its cheat table has no money effect in this build).

## Below the trainer

- **CHEATS.TXT**: named values from `cheats.txt` in the `mods` folder (Enter sets the number typed, Left/Right
  freezes it). This repository's `mods/cheats.txt` has Jason's health.
- **The memory search**: type the value the game shows (money, health), Enter, change it in the game, search
  again, and keep the place that is left; then Enter sets it and Left/Right freezes it. **W** shows which
  instructions write a kept value. See [MODS.md](MODS.md).
- **MODS**: lines added by mods (DLLs in the `mods` folder).

Money is not a cheat yet: the game keeps it encoded, and the 7 places that show it are only copies.

## Where the cheats come from

The trainer's map of the game's functions is VIper's, the trainer of the Whiplash contribution
(github.com/Ancient-Souzou/Whiplash-Contribution, LGPL); only the addresses were taken, and each function is
checked against the bytes it should start with before it is ever called. The game's own cheats (health, weather,
cars, wanted stars) were found in its cheat handler: see [MODS.md](MODS.md).
