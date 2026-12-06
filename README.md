<div align="center">

# AnyXboxSeries

**GTA VI on a Windows PC, on the edupode engine (our own engine, based on VIctory), with F8 cheats and a save editor
that no other launcher has built in.**

[![Julia's Launcher](https://img.shields.io/github/v/release/edupode/cold-project-vi?label=Julia%27s%20Launcher&style=for-the-badge&color=ff5fa2)](https://github.com/edupode/cold-project-vi/releases/latest)
[![Xbox Game Trainer](https://img.shields.io/github/v/release/edupode/Xbox-game-trainer?label=Xbox%20Game%20Trainer&style=for-the-badge&color=107c10)](https://github.com/edupode/Xbox-game-trainer/releases/latest)
![Windows x64](https://img.shields.io/static/v1?label=Platform&message=Windows%20x64%20%7C%20Linux&color=1f6feb&style=for-the-badge)
![No game files](https://img.shields.io/static/v1?label=Game%20files&message=none&color=555&style=for-the-badge)

**[Download Julia's Launcher](https://github.com/edupode/cold-project-vi/releases/latest)** ·
**[Download Xbox Game Trainer](https://github.com/edupode/Xbox-game-trainer/releases/latest)** ·
**[Discord](https://discord.gg/gtaport)**

*Made and tested by edupode, one release at a time.*

</div>

---

## Only here: F8 cheats and a save editor

Press **F8** in the game. The cheats are edupode's own work, **Xbox Game Trainer**: built into Julia's Launcher, and
the trainer's own program brings them to any other VIctory build too.

| | |
|---|---|
| 💰 **Money** | Up to **$50,000,000** in your pocket, kept in your saves |
| 🛡️ **Player** | Invincible, infinite ammo and stamina, never wanted, noclip, super jump, invisible, run faster, heal |
| 🔫 **Weapons** | All of them at once, or any of 93 by name |
| 🚗 **Vehicles** | Any of 327 by name, the game's cheat cars, repair, boost, bulletproof tyres, unbreakable car, make it yours |
| 📍 **Teleport** | The map waypoint, saved places, your home mailbox, safe and stash |
| 🌦️ **World** | Time, weather, slow motion, fewer people and cars (more FPS) |
| 💥 **Chaos** | Riots, explosions, bodyguards, everyone attacks you, throw the cars up |
| 🔎 **Memory** | Search the game's memory for a value, set it, freeze it |

### 💾 The save editor, now with everything in it (Xbox Game Trainer 1.5.0, 6 December 2026)

In Julia's Launcher (Hardware & ID > **Edit saves**) or the trainer's own window:

- **Everything**: every one of a save's ~160,000 values in a tree you can search, with the game's names wherever we
  know them. Change a value, copy or remove a list item, undo.
- **Compare two saves**: every value that differs, to see exactly what a mission or a purchase changed.
- **New save from this one**: a new slot made from your save, with every tab at its most if you want (new: tell us
  if it shows in the game's menu).
- The tabs: money, Lucia and Jason (levels, bars, skills), weapons, wardrobe, cars and garages, progress (challenges,
  awards, the 62 cheats) and the world (collectibles, map places, robberies), after Save Garage by NotHGM.
- A backup before every change.

## Made and tested by edupode

The AnyXboxSeries layer, the edupode engine build in Julia's Launcher, Xbox Game Trainer and its save editor are
edupode's work. Most of the time went into testing: in the running game, on real saves, and in timed runs on real
hardware.

| | |
|---|---|
| 🚀 **62 launcher releases in 10 days** | Julia's Launcher 0.3.0 (27 November 2026) to 0.3.61 (6 December 2026), each one built and published with notes on what it changed |
| 🛠️ **244 of the 504 engine commits** | on the engine's `edupode` branch since 26 November; the rest come from the forks credited below, merged and tried here |
| 🎮 **Cheats traced in the running game** | money, health, ammo, cars and the rest found in the game's memory and tried in the game before they shipped; the health cheat checked in three separate runs |
| 💾 **The save editor tried on real saves** | each value read, changed, written back and read again across a save's ~160,000 values, with a check that the edited save still decodes the same |
| 📈 **FPS measured, not guessed** | 8-minute walks outdoors, engines run in turns on the same laptop, only the frames the game rendered counted |
| 🖼️ **Screenshots in every game test** | faces, hair, water and streets looked at, not only the frame rate |
| 🧪 **7 Xbox Game Trainer releases in 6 days** | from the first test build on 1 December to 1.5.0 on 6 December |

Found something wrong? Tell us on [Discord](https://discord.gg/gtaport): your card, the launcher version and what
you did help the most.

## Where it stands (6 December 2026)

GTA VI runs on PC through **the edupode engine**, edupode's build of the VIctory engine (an Xbox Series layer for
Windows), released as **[Julia's Launcher 0.3.61](https://github.com/edupode/cold-project-vi/releases/latest)**. The
launcher sets the engine up for the PC it runs on (NVIDIA, AMD and Intel cards, 4 GB cards included) and updates
itself. 0.3.61 brings Xbox Game Trainer 1.5.0's save editor; the engine is the one of 0.3.60.

Measured on an NVIDIA RTX 5070 Ti Laptop GPU, walking outdoors, frames the game rendered (frame generation not
counted), runs of each engine taken in turns:

| Engine | Median | Series |
|---|---|---|
| 0.3.59 | 18.6 and 19.5 FPS | 8-minute walks, warm caches |
| 0.3.60 before its last port | 21.4 and 22.3 FPS | the same series |
| 0.3.60 as released (0.3.61 the same) | 42.9 and 41.6 ms a frame (23-24 FPS) | a later series; 43.5 and 44.0 ms without that last port |

Frame generation can show more frames on top (about 75 shown at 4X and 107 at 6X on the same laptop, one run each),
but it takes some rendered frames to do it. The goal is 30 rendered frames a second without it.

What changed in 0.3.60: the engine's submit work split across threads and the guest-memory guard (sixmoon's port,
credited to Biskwit, Belobug and trustno1-coder), batched journal reads, the retired-object queues split in 16, 4-6 GB
cards kept under their memory, and old shader caches pruned after 21 days. Full notes:
[release notes](https://github.com/edupode/cold-project-vi/blob/edupode/docs/RELEASE-NOTES.md).

Known issues: a GPU hang (0x887A0006) now and then, seen with the older engine too; some plants and boats drawn neon
green.

## Download

| What | Where |
|---|---|
| **Julia's Launcher** (the edupode engine, set up for you, with the F8 cheats and the save editor; Windows installer, Linux packages) | [Releases](https://github.com/edupode/cold-project-vi/releases/latest) |
| **Xbox Game Trainer** (the F8 cheats and the save editor for any VIctory build) | [Releases](https://github.com/edupode/Xbox-game-trainer/releases/latest) |
| **The AnyXboxSeries layer's sample** (Signal Run, a small Windows test game) | [Releases](https://github.com/edupode/anyxboxseries/releases) |

You need your own copy of the game. Nothing here contains game files. Single player only.

## What is in this repository

| Folder | What |
|---|---|
| `native/`, `viewer/`, `tools/`, `wsx-compat/` | The AnyXboxSeries layer: Direct3D 12 loader, PE mapper, import checker, shader tools. Described in [docs/LAYER.md](docs/LAYER.md). |
| `victory/` | A snapshot of the VIctory engine sources as they were on 25 November 2026. The current sources are in [edupode/cold-project-vi](https://github.com/edupode/cold-project-vi/tree/edupode) (branch `edupode`). |
| `NetRumble-Windows/` | A small Godot test game used for controller and presentation tests. |

The layer itself never started GTA VI (its status is in [docs/COMPATIBILITY.md](docs/COMPATIBILITY.md)); what it
found went into the VIctory build.

## Credits

The VIctory engine build stands on VIctory (Marvisak) and the forks credited in
[Julia's Launcher's README](https://github.com/edupode/cold-project-vi/tree/edupode#readme): the cgbj build,
Leonida's and AnyXboxSeries's work, VIctory-NVIDIA (trustno1-coder) and the forks it brought in, fxceless's rendering
fixes and an AMD fork (avatarmanz/VIctory-7900XTX). The layer's own references are in [CREDITS.md](CREDITS.md).
Everything not credited to someone else, and the testing of all of it, is edupode's.

## Licence

The AnyXboxSeries layer is open source under the [Common Public Attribution License 1.0](LICENSE). Keep the licence
and attribution notices with redistributed code; a product that includes covered code and shows it through a
graphical interface must credit **AnyXboxSeries by edupode** as Section 14 and Exhibit B set out. The exact
attribution is in [CREDITS.md](CREDITS.md). The VIctory sources under `victory/` keep their own GPL-3.0 licence.

Not affiliated with or endorsed by the game's developer or publisher, or by Microsoft.

## Contributing

Report the commands and results when you contribute a change, especially if it affects startup or driver selection.
The branch and push workflow is in [CONTRIBUTING.md](CONTRIBUTING.md).
