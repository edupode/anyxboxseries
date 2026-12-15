<div align="center">

# 🎮 Julia's Trainer Mod Loader

*Formerly Xbox Game Trainer. Now also a mod loader: a catalog of mods that install on any build.*

**Cheats for any VIctory build. Press F8 in the game.**

**A save editor that explains every value · English, Português, Français, Español, Deutsch, Italiano**

*Made by [edupode](https://github.com/edupode) · [Português](README.pt.md) · [Website](https://edupode.github.io/Xbox-game-trainer/)*

[![Download](https://img.shields.io/github/v/release/edupode/Xbox-game-trainer?include_prereleases&label=download&style=for-the-badge&color=107c10)](https://github.com/edupode/Xbox-game-trainer/releases)
[![Discord](https://img.shields.io/badge/discord-gtaport-5865F2?style=for-the-badge&logo=discord&logoColor=white)](https://discord.gg/gtaport)
[![License: GPL-3.0 + attribution](https://img.shields.io/badge/license-GPL--3.0%20%2B%20attribution-5cd65c?style=for-the-badge)](LICENSE)

</div>

---

## [1.11.0 preview and controls](docs/preview-1.11.0.md)

Story mode only. The new mods and crash mitigations are awaiting in-game verification.

## Install in one click

1. Download **`XboxGameTrainer.exe`** from the [releases](https://github.com/edupode/Xbox-game-trainer/releases) and run it.
2. That's it. It finds your build, installs the cheats and looks for updates. Keep it open (or in the tray) and start the game as usual.
3. In the game, press **F8**.

It works with every VIctory build, without changing any of the build's files:

| Your build | What the trainer does |
|---|---|
| **Julia's Launcher** 0.3.57 or later | Puts `victory_cheats.dll` in the `mods` folder beside its `victory.exe`; the engine draws the F8 page. |
| **NV, NV-Next, Foxhound** | Puts the DLL in `%LOCALAPPDATA%\victory\mods`, which these builds load by themselves. |
| **Any other build** (Hydra, DexNom, low-end, XEN...) | While the trainer is open, it puts the DLL in the game when it starts. The DLL finds the game and draws the F8 page in a window of its own over it. |
| felicienradio's, or Julia's Launcher before 0.3.57 | Already have F8 cheats inside: left alone. |

> **Uninstall** in the same window removes the DLL from every folder it put it in.

> 🧪 **Being tested.** This version was built and not yet tried on every build. If something breaks, tell us on [Discord](https://discord.gg/gtaport) or open an [issue](https://github.com/edupode/Xbox-game-trainer/issues).

## What's in it

| Section | Cheats |
|---|---|
| **Money** | **Up to $50,000,000 in your pocket** (type it, or +$1,000,000), kept in your saves · a minus takes money away |
| **Player** | Invincible · infinite ammo · infinite stamina · never wanted · run speed up to 2x · heal now · wanted level 0-6 · noclip (WASD level, Space/Ctrl vertical, Shift fast, Alt precise) · never fall over · **never fall off bikes** · **shrug off hits** · **ghost** · invisible · breathe under water · super jump · heal fast · drunk · no gravity · everyone ignores you · dry off · call off the police reports |
| **Weapons** | Give all weapons · any weapon by name (93) |
| **Vehicles** | Spawn any vehicle by name (327) · the game's 8 cheat cars · repair · flip upright · boost · no damage · bulletproof tyres · car repairs itself · faster car · unbreakable car (no dents) · car always clean · make this car yours · unlock the cars around |
| **Teleport** | To the map waypoint · 10 m ahead · save places and go back to them · home mailbox, home safe and a product stash for every player |
| **World** | Time of day · freeze time · any weather · **wind 0-40 m/s** · slow motion · **people and traffic density** (fewer = more FPS) · put out the fires around |
| **Chaos** | Arm everyone · riot · everyone attacks you · throw the cars or the people up · clear the area · bodyguards · blow up the cars around · explosion ahead · pop the heads around · **hands up, everyone** · **everyone cowers** · people run from you · neutral pedestrians flee |
| **18+ (adults only)** | ⚠️ **Nudity. For adult players only (18+).** Take your clothes off · everyone around naked. Only characters the game names as adults are ever undressed, never children; anyone else stays dressed |
| **Memory** | Search the game's memory for a value, keep it, set it, freeze it · named values from `cheats.txt` |

Keys: **Up/Down** pick, **Enter** does it, **Left/Right** change a value, **letters** jump in lists, **Page Up/Down** ten at a time, **Esc** or **F8** close.

### About the money

- The money goes in your pocket at once and you can spend it; the HUD shows the new figure at your next pickup or the next load.
- The game normally cuts the pocket to **$20,000** when a save loads. The trainer lifts that limit when the game starts, so **keep the trainer on when you load a save with more**: loaded without it, the pocket goes back to $20,000.
- **$50,000,000 a box at most** (pocket, stash, account). The game adds money in 32-bit numbers: with higher limits (1.2.0 and 1.3.0 used 999,999,999) the bank showed a negative account limit. A save with more is cut to $50,000,000 when it loads with 1.3.1.

## Mods (1.8.0)

The **Mods** button opens the catalog: mods made for the loader, downloaded and checked (signed list, SHA-256 of every
file) and installed on any build with one click; **Remove** takes them out again. Mods run beside the F8 cheats, off
the same hook. Each mod shows how to use it (its keys) in the Mods window.

| Mod | What it does |
|---|---|
| **Zombies** | People shamble and come for you when they hear you: walking is quiet, running and shooting are not. Traffic is thinned and distant lights go dark. Weather can be configured when the build supports it. |
| **Every door opens** | Locked doors open. `force = on` also opens the ones a mission keeps shut. |
| **Quick shower** | Showers take a fraction of the time. |
| **Superpowers** | **G** fly, **X** (held) eye laser, **Z** shockwave that throws people and cars; invincible. |
| **Gravity gun** | **T** grabs the person or car you look at, **Y** throws it. |
| **Low gravity** | **L**: the whole world falls slowly, like on the Moon. |
| **Shatter car glass** | **B** breaks every window of every car within 25 m. |
| **Body swap** | **F6** turns you into the person nearest to you, **F7** back to your character. |

### External projects

Other public story-mode projects have their own loaders and menus. Check each project's documentation and license. These cannot be installed through this trainer's **Mods** button.

- [Kerosene](https://github.com/ACDevkit/Kerosene), a separate menu with mods for compatible builds.
- [VIper](https://github.com/viper-community/viper), with its own loader and catalog.
- [ScriptHook VI](https://github.com/modpapi/scripthook-vi), an offline story-mode trainer with a separate API.
- [Persistent Bodyguard](https://github.com/affifuddin-hazam/persistent-bodyguard), persistent bodyguards for ViceHook. It needs that loader and game build 1.0.2.1. The author reports one crash while loading a save from the pause menu.
- [Flying Cars](https://github.com/iMex6K/FlyingCarsGTAVI), flying cars for VISE, with its own installation.
- [QuicksilverVI](https://github.com/ApolloVulpez/QuicksilverVI), super-speed powers for VISE. It is closed source and licensed for personal use.

Versions and compatibility can change. Check each repository's requirements before installing.

> 🧪 **Being tested.** The mods were built and checked against the game's code, not yet played. Tell us on
> [Discord](https://discord.gg/gtaport) what works.

Make your own: the guide and the public API are in [`docs/MODDING.md`](docs/MODDING.md); start from [`mods/example`](mods/example).

## Save editor

The **Save editor** button in the launcher opens your saves (it finds the game's save folders by itself, or you
pick one):

- **Money**: each character's cash in the pocket and stash at home, set to any amount up to $50,000,000.
- **Lucia / Jason** (1.4.0): levels, the health, stamina, melee and focus bars, skills and specials.
- **Weapons**: ammo filled and the missing types, every checked gun, finishes, extra parts.
- **Wardrobe**: every piece of clothing the game has written in a save; saved outfits (experimental).
- **Cars**: every garage, turbo, transmission and nitrous on parked cars.
- **Progress** and **World**: challenges, awards, stunts, meditation, activities, the 62 cheats, collectibles, map
  places, robberies, hoops, gyms and the compendium.
- These tabs are based on [Save Garage](https://github.com/NotHGM/save-garage) by NotHGM (GPL-3.0). An edited save loaded in the
  game on our test; tell us if one does not.
- **Everything (every value)** (1.5.0): every one of a save's ~160,000 values in a tree, searchable; the game's
  hashed names are shown wherever the editor knows them (513 names, e.g. `bank_checking`). Change a value, copy or
  remove a list item, undo, and **Compare with another save** to see what changed between two saves (double-click
  a row to jump to it). The changes are written with the tabs' by **Save changes**.
- **New save from this one** (1.5.0): makes a new slot (SARC0001 to SARC0014, a free one) from the open save, with a
  title of your choice and, if you leave the box on, every tab at its most. The original is not touched.
  🧪 Made and checked against the game's save format; not yet loaded from the game's menu: tell us if it does not
  show there.
- **What each value is** (1.6.0): pick any value in Everything and the editor says what it is (the clock, a
  character's bars and skills, the money, an inventory item, a car's record...), what kind of value it holds, which
  part of the save and which tab it belongs to, and, for a value nobody has worked out yet, how to find out safely
  (compare two saves). About 100 of the save's own keys and 20 of its parts are explained, plus every name the
  editor knows; unnamed keys get a short label in the tree.
- **New save** (1.7.0): the new save's name is cleaned and cut to what the game holds, and the save is read back
  from the disk before it shows in the list.
- **Six languages** (1.6.0): English, Português, Français, Español, Deutsch and Italiano, picked from the menu at
  the top right of the trainer and of the save editor (or `--lang fr`); every text of both windows is translated.
- **Export JSON / Import JSON**: the whole save as a text file, to change anything else by hand and put it back.
- A copy of the save goes to `%LOCALAPPDATA%\XboxGameTrainer\save-backups` before every change (**Backups** opens it).
- Close the game first. Over $20,000 a character, load the save with the trainer on (see above).
- The game's save keys are not part of the trainer: the first time, **Download the key file** fetches the file a
  third party publishes them in and checks it, or **Load a key file** takes a copy you have.

## Game logs

When a game of another build closes, the trainer sends edupode a log of it: the PC's parts, which build, how long it ran
and how it ended, and the end of the game's and the trainer's logs, with your user name taken out of every path. It is
how we find what breaks on PCs and builds we do not have. Never your files, saves or IP. It asks the first time, and the
box in its window turns it off.

## Build it yourself

You need [Rust](https://rustup.rs) (with the Visual Studio C++ build tools) on Windows. Then:

```
git clone https://github.com/edupode/Xbox-game-trainer
cd Xbox-game-trainer
build.cmd
```

`build.cmd` builds the DLL (`crates/victory-cheats`) with cargo and `XboxGameTrainer.exe` (`launcher/`) with the C#
compiler that ships with Windows, the DLL inside it. GitHub Actions does the same on every push
([build.yml](.github/workflows/build.yml)).

| Folder | What |
|---|---|
| [`crates/victory-cheats`](crates/victory-cheats) | The DLL: trainer, memory search, F8 page, the overlay and the standalone start for builds without mod API 2 |
| [`crates/victory-mod-api`](crates/victory-mod-api) | VIctory's mod API version 2 (`victory_mod_init`), shared with Julia's Launcher's engine |
| [`launcher`](launcher) | The one-click launcher (C#, .NET Framework 4) |

## ❤️ Credits: please keep them

This is **edupode's** work. You are welcome to use it, change it and share it under the [license](LICENSE),
**as long as you credit edupode and link this repository** wherever you use it (your README, your release notes,
your mod page, your video description):

```
Julia's Trainer Mod Loader (formerly Xbox Game Trainer) by edupode — https://github.com/edupode/Xbox-game-trainer
```

The credits are part of the program: the F8 page, the overlay, the launcher and the log all show them. Builds that
take them out break the license (section 7(b)).

It also stands on other people's work, credited in [CREDITS.md](CREDITS.md): VIper's map of the game's functions
(Whiplash contribution, LGPL), rage.tools' native handler table, ScriptHook VI's NativeDB (CC BY 4.0) and the VIctory engine.

## Legal

No game files are in this repository or in its releases, and nothing extracted from a game: only our own code. You need
your **own legally obtained copy** of the game; this project does not provide one or help to get one. Single player only.
"Xbox" is a trademark of Microsoft; every other name belongs to its owner. Not affiliated with or endorsed by Microsoft or
any game publisher. Rights holders: see [LEGAL.md](LEGAL.md) to reach us.

## Community

Questions, bugs, ideas: **[discord.gg/gtaport](https://discord.gg/gtaport)**.

## Good to know

- Single player only. Use it on your own copy of the game.
- Some cheats are still being tested (marked "being tested" in the menu).
- Antivirus programs sometimes flag trainers, because they change a game's memory and put a DLL in it. All the source is here.
