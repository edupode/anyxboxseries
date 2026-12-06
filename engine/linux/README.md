# VIctory on Linux and Steam Deck

VIctory and Julia's Launcher are Windows programs: the engine is built on Direct3D 12 and Windows APIs throughout,
so there is no native Linux build of them. The Linux package holds **the same programs as the Windows release**,
**Julia's Launcher for Linux** (a native window) and a script, `play.sh`, that runs the engine through **Proton or
Wine**, with **vkd3d-proton** as the Direct3D 12.

You need your **own legally obtained copy** of the game. This package holds no game files and does not help to get
any (see [LEGAL.md](../LEGAL.md)).

> [!WARNING]
> Linux support is new. The script and the launcher's Linux changes were written and built on Windows; the
> settings the engine uses under Wine come from a Linux tester's measurements (RX 9070 XT, CachyOS,
> proton-cachyos 11 with vkd3d-proton 3.2). Tell us how it goes, with your logs.

## What you need

- **64-bit Linux** or a **Steam Deck** (SteamOS 3).
- **Proton 9 or newer** (Steam's own, GE-Proton or proton-cachyos), or **Wine 9 or newer** with
  [vkd3d-proton](https://github.com/HansKristian-Work/vkd3d-proton) in its prefix (`winetricks` puts it there).
  Proton is the easier way: it brings vkd3d-proton and DXVK. Install it from Steam (any Windows game's
  *Properties > Compatibility*, or the *Proton* entries in the library's tools), or put GE-Proton / proton-cachyos
  in `~/.steam/root/compatibilitytools.d`.
- **A recent Vulkan driver**: Mesa (RADV) for AMD and Intel, NVIDIA's proprietary driver for NVIDIA. Older drivers
  lack what vkd3d-proton needs.
- **The same graphics card and memory as on Windows**: a dedicated card with 6 GB or more, 16 GB of RAM or more
  (about 20 GB are used; swap helps).
- **`vm.max_map_count` of 1048576** (SteamOS, Fedora, Arch and CachyOS already have it). The engine maps the game's
  memory in many pieces, and the old default (65530) can stop it. `./play.sh --check` tells you, and how to raise it.

## Starting

There are three downloads with the same programs inside; take one:

- **`VIctory-Linux-<version>-x86_64.AppImage`**: one file. `chmod +x` it and open it (or double-click it in your file
  manager).
- **`VIctory-Linux-<version>.tar.gz`** or **`.zip`**: a folder.

```sh
tar -xzf VIctory-Linux-*.tar.gz -C ~/Games       # or: unzip VIctory-Linux-*.zip -d ~/Games/victory
cd ~/Games/VIctory-Linux-*
./play.sh --check        # the Proton/Wine found, Vulkan, the memory map limit
./play.sh                # Julia's Launcher for Linux
```

### Julia's Launcher for Linux

A native window (Python 3 with Tkinter; no Wine for the window itself), by edupode like the Windows one. It offers:

- **your game folder**, checked as the Windows launcher checks it (the executable, how many of the game's archives
  and data files are there; it shows counts, never names);
- the **mode** (Recommended, Fastest, Sharp, Modest PC, Ultra Low, or **Custom**: a mode to start from, the world's
  resolution, the largest texture, the frame cap and more `VICTORY_*` switches) and its **version 1 or 2**;
- the **output size** (720p, 1080p, 1440p, 2160p) and the **console profile** (Series S, or Series X for the game's own
  higher outputs);
- **frame generation**: off, VIctory's own 2X-4X, or NVIDIA Smooth Motion through the Linux driver (RTX 40/50);
- the **F8 cheats** (Xbox Game Trainer by edupode) on or off;
- **Proton / Wine**: automatic, one from the list, or a folder of your own; MangoHud and gamescope;
- **PLAY**, **Stop**, **Check this PC**, the session's output as it runs, **Open logs**, Discord and the credits.

The modes' settings are the ones the Windows launcher makes (`Julia's Launcher.exe --print-env`), the folder check and
the credits are taken from its source when the package is built, and the game starts through `play.sh --mode`, so
both launchers start the game the same way. Settings are kept in `~/.config/victory-linux/launcher.json`.

Without Tkinter (`python3-tk` on Debian/Ubuntu, `tk` on Arch and SteamOS, `python3-tkinter` on Fedora) it asks with
[zenity](https://gitlab.gnome.org/GNOME/zenity) dialogs instead, which SteamOS has. `./julia-launcher.py --zenity` asks
that way on purpose.

### Without a launcher

```sh
./play.sh --list-modes
./play.sh --mode UltraLow --game /path/to/your/game     # the folder is remembered
./play.sh --mode Recommended --version 1 --output 1440p --framegen vi2 --cheats on
```

From the AppImage: `./VIctory-Linux-*.AppImage play.sh --mode UltraLow --game /path/to/your/game`.

`--mode` starts the game straight away with a mode's settings: the ones the Windows launcher made in this prefix once
it has run there, else the ones in `modes/` (made by the release's build, for a 12 GB card). Any `VICTORY_*` variable
already in your environment is kept over the mode's, e.g. `VICTORY_FPS_MAX=30 ./play.sh --mode UltraLow`. The session
log is in `~/.local/share/victory-linux/logs`.

More options (see `./play.sh --help`):

- `--output 720p|1080p|1440p|2160p`, `--framegen off|vi2|vi3|vi4|smooth`, `--cheats on|off`: the launcher's choices;
- `--console series-x`: the Series X profile, the game's own higher outputs (4K with its 2/3 render scale), more
  video memory and RAM. The launchers' default is Series S;
- `--gamescope "-w 3840 -h 2160 -W 2560 -H 1440 -f"`: inside [gamescope](https://github.com/ValveSoftware/gamescope),
  e.g. a 4K output on a 1440p screen;
- `--mangohud`: [MangoHud](https://github.com/flightlessmango/MangoHud)'s overlay, for frame times.

`play.sh` picks a runner by itself: proton-cachyos first (what the Linux tests ran on), then GE-Proton, Proton
Experimental, the newest Proton, then the system's Wine. `--runner <folder or wine>` picks one yourself and
`--list-runners` shows what was found. With [umu-launcher](https://github.com/Open-Wine-Components/umu-launcher)
installed, Proton runs inside Steam's runtime through `umu-run` (`--no-umu` turns that off). It warns when less than
about 12 GiB of RAM are free (the game swaps and stutters below that) and stops Wine's server for its prefix when the
game ends.

Everything lives in `~/.local/share/victory-linux` (`--prefix` or `VI_LINUX_HOME` for another folder): its own Wine
prefix, logs (`logs/`), vkd3d-proton's shader cache (`vkd3d-cache/`), the engine's cache and data, the mods folder
with the F8 cheats. Nothing is installed elsewhere.

### The Windows launcher under Wine

`./play.sh --windows-launcher` starts the Windows Julia's Launcher under Wine Mono. Under Wine it skips the Setup steps
that only mean something on Windows and does not offer the engine switches that broke there, but in our only test
(Wine 9.0 with Wine Mono 8.1) **its window never appeared**. `./play.sh --dotnet` once installs Microsoft's .NET
Framework 4.8 in the prefix in place of Wine Mono (slow, not tested by us either). Use Julia's Launcher for Linux.

## Steam Deck

- **Desktop Mode**: as above, from Konsole. Start with **UltraLow**.
- **Game Mode**: in Desktop Mode, *Steam > Games > Add a Non-Steam Game to My Library*, browse to the AppImage or
  to `play.sh` (file type: All Files), then in its *Properties*:
  - *Launch Options*: nothing for Julia's Launcher for Linux (touch screen or trackpad), or
    `--mode UltraLow --game /home/deck/path/to/your/game` with `play.sh` (`play.sh --mode ...` with the AppImage) to
    start the game straight away;
  - *Compatibility*: **leave it off**: these are Linux programs, and `play.sh` picks Proton itself.
- The Deck's 16 GB are shared between the processor and the graphics: expect low FPS and long loading. Not tested
  on a Deck yet.

## What is different under Linux

The engine finds Wine by itself and sets these, whatever the launcher chose (`crates/victory-gpu/src/wine.rs`):

| Setting | Under Wine | Why |
|---|---|---|
| `VICTORY_THIN`, `VICTORY_UPLOAD_AHEAD`, `VICTORY_UNDER_WIDE` | 0 | they make many small memory calls, each a round trip to Wine's single-threaded server |
| `VICTORY_JOIN_PARTS` | 1 | the same |
| `VICTORY_PIPELINE_WAIT_MS` | 30 | a few pipelines never finish compiling on RADV, and a long wait was paid every frame |
| `VICTORY_PORT_CONSTANTS` | 0 | drew an all-black window under RADV/vkd3d-proton |
| `VICTORY_FAULT_UNLOCKED`, `VICTORY_SAFE_COPY` | 0 | crashed on memory faults Wine did not route in time |
| `VICTORY_CARD_STEPS` | 1 | 2 corrupted faces on RDNA 3/4 |

With `THIN=0 JOIN_PARTS=1 UPLOAD_AHEAD=0 PIPELINE_WAIT_MS=30`, a Linux tester's frames went from 328 ms to 117 ms on another VIctory build.
`VICTORY_WINE=0` keeps the launcher's values (for testing).

Not available under Linux: NVIDIA Smooth Motion through the Windows driver profile, AMD Fluid Motion Frames,
NVSmooth30 and the Resizable BAR set-up; these are Windows driver features. Instead you can try (not tested by us):

- `--smooth-motion`: NVIDIA RTX 40/50, the Linux driver's own Smooth Motion (recent drivers);
- `--nvapi`: NVIDIA, exposes NVAPI to the game for DLSS (`PROTON_ENABLE_NVAPI=1`).

## Known limits

- **Slower than Windows on the same PC**: the engine's memory bookkeeping goes through Wine's server, and a memory
  fault is a Linux signal before Wine handles it. The settings above take most of it back.
- **The first minutes stutter** while vkd3d-proton compiles pipelines; its cache is kept for the next games.
- A `D3D12Core.dll` beside `victory.exe` (Microsoft's Agility SDK, for Windows 10) would be loaded in place of
  vkd3d-proton's: `play.sh` renames it to `D3D12Core.dll.windows`. The `D3D12` folder's copy is never read there.
- Hardware sharing and some of the launcher's hardware readings (video memory, Resizable BAR) may be missing or
  wrong under Wine.

## Credits

Several of `play.sh`'s and Julia's Launcher for Linux's choices come from [VIctory-xmem](https://github.com/lobomfz/VIctory-xmem) by lobomfz (GPL-3.0),
the Linux-first VIctory fork, and from [xmem-launcher](https://github.com/k-qno1/xmem-launcher) by k-qno1: where Proton
is looked for, `GLIBC_TUNABLES=glibc.pthread.rseq=0` and fsync, no `winemenubuilder`, the free-memory warning, Wine's
server stopped after the game, gamescope and MangoHud. xmem goes further, with a patched RADV, vkd3d-proton and
wineserver built for its own engine; this package runs the Windows release as it is.

## Logs and problems

- `./play.sh --debug ...` writes Proton's and vkd3d-proton's logs to `~/.local/share/victory-linux/logs`.
- **Open logs** in Julia's Launcher for Linux opens the folder with each session's log.
- Bugs: an [issue](https://github.com/edupode/cold-project-vi/issues) with your distribution, Proton/Wine version,
  graphics card and driver, the mode, and the logs.
