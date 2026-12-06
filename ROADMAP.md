# Roadmap

*Rebuilt on 6 December 2026, after Julia's Launcher 0.3.62 and Xbox Game Trainer 1.6.0. [Português](ROADMAP.pt.md)*

Everything we make, in one plan: the **edupode engine** and **Julia's Launcher**, the **F8 cheats**, the
**save editor**, and how all of it is **seen and measured** by the trackers. Each item says where it lands and
how we check it. Nothing ships as done until it has been seen working in the game (with pictures) or, for the save
editor, written, read back and loaded.

## Where we stand

| | Now |
|---|---|
| Engine | 0.3.62: 23-24 FPS rendered walking outdoors on an RTX 5070 Ti Laptop GPU, no frame generation. The players' median is about 12 (older engines and smaller cards included) |
| Cheats | F8 on every VIctory build: money, player, 93 weapons, 327 vehicles, teleports, world, chaos, memory search |
| Save editor | 9 tabs, Everything (~160,000 values, each explained), compare, new save, 6 languages |
| PortWatch | AnyXboxSeries is still scored as the old layer (watchlist, 22 Nov). The edupode engine itself is not on the board |

## Findings that shaped this plan

- **PortWatch only reads READMEs.** Every 3 hours its scout refreshes stars, pushes and commits, and hashes each
  README. Releases are not looked at. A changed README is queued for a Claude review, but that review is off
  (no key), so scores are set by hand by the maintainer. What the scout does do: it lists README lines that
  claim a milestone ("GTA VI is playable…", "story mode", "driving") in its public change log. Maintainers who
  think a project is mis-scored can open an issue with evidence.
- **PortWatch Lab** is where builds get measured, with one fixed rule: a 4K output rendered at 1440p (DLSS or FSR
  on Quality), no frame generation of any kind, a frame-time log of 60 seconds or more from PresentMon, CapFrameX
  or OCAT (`MsBetweenPresents`), 4K screenshots as evidence, and the video memory and RAM used. Its score is
  40 % frame rate (average FPS ÷ 30), 40 % picture (lighting, shadows, textures, characters, vegetation, water,
  sky, reflections) and 20 % memory (full marks within 8 GB of video memory and 16 GB of RAM).
- **The highest frame rates reported** elsewhere are on AMD: RAZDA4A XEN Wave 11 (52 FPS on an RX 9070 XT) and
  Victory Fast (36.5 FPS on the same card), both as press reports, frame generation not always stated.
  PortWatch's verified board without frame generation tops out at 20-25 FPS (CGBJ, Belobug, VIctory-NVIDIA).
  XEN's own pages (read 6 Dec, before its repository was taken down) give **12.9 FPS without frame generation**
  walking on an RX 9060 XT and about 31 on a Ryzen 7800X3D; the 52 counts frame generation. XEN ships only
  executables, no source, so nothing of it can be ported; its ideas are listed under B1.
- **No hidden developer menu in this build.** The executable is a `master` (final) build: a scan of its
  214,796 text strings found no debug menu, widget bank or developer command line, only `CHEAT%d` (the game's own
  cheat codes) and tuning tables (wanted, crime, flee, task). So we build our own developer tools on top of the
  game's script natives, which the trainer already calls safely.

## A. Seen and measured

| # | What | Lands in | Check |
|---|---|---|---|
| A1 | **Get the edupode engine on PortWatch**: an issue with evidence (verified FPS, pictures, the milestone ladder, the players' hardware page), drafted in [docs/portwatch-issue.md](docs/portwatch-issue.md) | PortWatch | The board lists it |
| A2 | **PortWatch Lab test** in Julia's Launcher: one click sets the Lab's rule (4K output, 1440p render, DLSS or FSR Quality, every frame generation off); the engine writes a PresentMon-style frame-time CSV for the run and takes 4K screenshots; the launcher shows where to send them | Launcher 0.3.63 + engine | A run's CSV opens in the Lab's own reader |
| A3 | **Memory figures** in that test and on F3: peak video memory and RAM at 1440p → 4K, as the Lab counts them | Engine | Same numbers as Task Manager |
| A4 | **Card table on the current engine only** on Hardware & ID (the players' averages), so old engines stop pulling it down; labelled as such | Hardware worker (its owner deploys it) | Both figures shown side by side |
| A5 | Every README keeps one true, plain milestone line PortWatch can read; AnyXboxSeries asks for a new assessment once A1 is in | READMEs | The scout's change log names it |

## B. Frame rate: 30 rendered FPS without frame generation

| # | What | Check |
|---|---|---|
| B1 | **Read the fastest builds**. Done for XEN (6 Dec): binaries only; its ideas we do not have yet are content-addressed descriptor tables with reused SRV templates, batched physical page mapping that skips mappings already in place, a faster audio decoder, an intro skip and a "compiling shaders" banner (we already keep upload and read-back buffers). VIctory-NVIDIA is Darner, read on 4 Dec: its measured switches are the list to port. Victory Fast: no source found | A/B walking outdoors, 8 minutes, frames the game rendered |
| B2 | **Mandy's list for NVIDIA**: paired lanes for the ~34 wave64 programs we run approximately, PORT_DESCRIPTORS, COPY_SCOPED, ALIAS_DIRECT | Same A/B, plus pictures (shadows, hair, temporal resolves) |
| B3 | Renderer ports 2, 5 and 7 (we have 1 and 6) | Same A/B |
| B4 | The mid-game crash at `victory-image.dll+0x23cf683` (2-20 minutes in, NVIDIA and AMD) | Players' reports after the release |
| B5 | FPS counted only while the game is played (0.3.62, done); next: the per-frame log of A2 also feeds the players' averages | Launcher log |

## C. F8 cheats: our own developer menu

| # | What | Check |
|---|---|---|
| C1 | **DEV section**: coordinates and heading on screen, teleport to typed coordinates, copy where you are, free camera, hide the HUD (photo mode), screen filters (the game's time-cycle modifiers), load closed interiors, what is under the crosshair (model, owner, health) | Each one seen in a picture |
| C2 | **Native console**: call any script native by name (the NativeDB names we already use) with typed arguments, results shown; a list of favourites | A native's result checked against the game |
| C3 | **All 62 of the game's own cheats** in F8, by name. Mapped 6 Dec ([GAME-CHEATS.md](https://github.com/edupode/Xbox-game-trainer/blob/main/docs/GAME-CHEATS.md)): this build's own table has 16 entries (14 effects) and none of the final game's 62 ids is in its code, so the list calls the game where it can and our own code elsewhere: 4 in the game's table, 6 in F8, 27 close, 25 to do. The F8 GAME CHEATS line with all 62 is in the trainer's main branch (6 Dec), out with 1.7.0 | Each cheat's effect seen |
| C4 | **Switch between Lucia and Jason** anywhere; wear a saved outfit; paint and tune the car you are in; spawn people and animals by name | Pictures |
| C5 | **Hotkeys** for any F8 line, cheat presets, and an on-screen list of what is on | Kept across games |
| C6 | **Tuning switches**: the game's wanted, crime and flee tuning, and more people and cars on strong PCs, as data overrides | The game reads them (log) and behaves so |

## D. Save editor

| # | What | Check |
|---|---|---|
| D1 | **Story missions**: find each mission's flags with Compare on saves taken before and after it, then a Missions tab to mark one done or play it again | The game loads the save at the right point |
| D2 | **Where you start**: in the trainer's main branch (6 Dec), out with 1.7.0 as experimental. The World tab puts the start point on a place (home, the stash, your own F8 places) or typed x y z; the save keeps it twice (the start part and the player's position) and both are written, nothing else; the harness checks it | The game loads there, outdoors and indoors |
| D3 | **Cars**: decode the vehicle record bytes (model, colours, parts) so any car can be put in a garage | The car is there in the game |
| D4 | **Wardrobe by name**: every piece and outfit by its in-game name, tattoos and hair if the save holds them | Names match the game |
| D5 | **Names everyone shares**: done in the trainer's main branch (6 Dec), out with 1.7.0. [names/save-names.txt](https://github.com/edupode/Xbox-game-trainer/blob/main/names/save-names.txt) is read when Everything opens; "Suggest a name..." makes a line from what you know (checked against the hash when it is the game's name), shows it at once and opens an issue | A new name shows on another PC |
| D6 | **Snapshots**: every version of a save kept, a timeline, restore any, compare any two | Restore gives the same bytes |
| D7 | Each written save is already read back; the harness now also checks that a value set changes no other byte, and that a money edit changes only the planned values (done 6 Dec) | The harness: all passed on two saves |

## E. Everywhere

| # | What |
|---|---|
| E1 | Julia's Launcher in the trainer's six languages (it has English, Portuguese and French) |
| E2 | The trainer's website and READMEs in the six languages |
| E3 | The players' hardware and FPS pages linked from every README, refreshed by the sync |

## Order

1. **Now**: A1 draft, D7, D5, C3 mapping, B1 reading (no game needed). Done on 6 Dec, except posting A1.
2. **Trainer 1.7.0**: C1 DEV section, C3 the 62 cheats, D2 start point, D5 shared names.
3. **Launcher 0.3.63**: A2 PortWatch Lab test, A3 memory figures, E1 languages.
4. **Engine**: B1 and B2 ports, one at a time, measured; B4 the mid-game crash.
5. **Trainer 1.8.0**: C2 native console, C4, D1 story missions, D3 cars.
6. Then D4, D6, C5, C6.
