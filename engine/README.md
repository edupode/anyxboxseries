<div align="center">

<img src="https://capsule-render.vercel.app/api?type=waving&height=180&color=0:ff5fa2,50:ffc371,100:5f6dff&text=Cold%20Project%20VI&fontColor=ffffff&fontSize=54&fontAlignY=36&desc=edupode%20remake%20%E2%80%94%20Xbox%20Series%20emulation%20on%20an%20RTX%20laptop&descAlignY=58&animation=fadeIn" alt="Cold Project VI - edupode remake" width="100%"/>

<a href="#where-it-stands"><img src="https://readme-typing-svg.demolab.com?font=Fira+Code&weight=600&size=20&pause=1200&color=FF5FA2&center=true&vCenter=true&width=680&lines=0.3.54%3A+any+car%2C+any+weapon%2C+noclip%2C+teleports;Open+world+22-26+fps%2C+cutscenes+35%2B%2C+menus+60;NVIDIA+Smooth+Motion+set+up+for+you;Pipelines+loaded+before+the+game+opens;VI+Launcher%3A+one+window+to+build+and+play;Missions+playable%2C+long+sessions+without+crashes" alt="animation"/></a>

<p>
  <a href="#quick-start-julias-launcher"><img src="https://img.shields.io/badge/%F0%9F%8E%AE%20Julia%27s%20Launcher-start%20here-ff5fa2?style=for-the-badge" alt="Julia's Launcher"/></a>
  <a href="docs/GUIDE-30FPS.md"><img src="https://img.shields.io/badge/Guide-English-C8102E?style=for-the-badge" alt="Guide"/></a>
  <a href="README.pt.md"><img src="https://img.shields.io/badge/Leia%20em-Portugu%C3%AAs-006600?style=for-the-badge" alt="Portugues"/></a>
  <a href="README.fr.md"><img src="https://img.shields.io/badge/Lire%20en-Fran%C3%A7ais-0055A4?style=for-the-badge" alt="Francais"/></a>
  <a href="https://github.com/edupode"><img src="https://img.shields.io/badge/by-%40edupode-222?style=for-the-badge&logo=github" alt="by edupode"/></a>
</p>

<p>
  <img src="https://img.shields.io/badge/fps-22--26%20open%20world%20%7C%2060%20menus-ff5f6d?style=flat-square" alt="fps"/>
  <img src="https://img.shields.io/badge/VRAM-6--8%20GB%20of%2012-ffc371?style=flat-square" alt="VRAM"/>
  <img src="https://img.shields.io/badge/RAM-~20%20GB-ffc371?style=flat-square" alt="RAM"/>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?style=flat-square&logo=windows" alt="Windows"/>
  <img src="https://img.shields.io/badge/Linux-Proton%20%7C%20Steam%20Deck-FCC624?style=flat-square&logo=linux&logoColor=black" alt="Linux, Steam Deck"/>
  <img src="https://img.shields.io/badge/GPU-NVIDIA%20%7C%20AMD%20%7C%20Intel-76B900?style=flat-square" alt="NVIDIA, AMD, Intel"/>
  <img src="https://img.shields.io/badge/F8-cheats%20%7C%20mods-845ec2?style=flat-square" alt="F8 cheats and mods"/>
  <img src="https://img.shields.io/badge/Rust-pinned-B7410E?style=flat-square&logo=rust" alt="Rust"/>
  <img src="https://img.shields.io/badge/license-GPL--3.0-845ec2?style=flat-square" alt="GPL-3.0"/>
</p>

<p>
  <a href="#quick-start-julias-launcher"><img src="https://img.shields.io/badge/%E2%96%B6%20Run-222?style=for-the-badge" alt="Run"/></a>
  <a href="#modes"><img src="https://img.shields.io/badge/%E2%9A%A1%20Modes-222?style=for-the-badge" alt="Modes"/></a>
  <a href="#controls"><img src="https://img.shields.io/badge/%F0%9F%95%B9%20Controls-222?style=for-the-badge" alt="Controls"/></a>
  <a href="#where-it-stands"><img src="https://img.shields.io/badge/%F0%9F%93%8B%20Status-222?style=for-the-badge" alt="Status"/></a>
</p>

</div>

> [!NOTE]
> **This is a remake by [@edupode](https://github.com/edupode)** of the Cold Project VI idea, internally
> called **"luz"** (Portuguese for *light*, after the lighting work it started with). It combines
> VIctory (Marvisak), the cgbj build (cputroll/cgbj-reupload), Leonidas's and
> AnyXboxSeries's work, the VIctory-NVIDIA fork (trustno1-coder) and through it foxhound (readmet3xt-lab), cool_fox (codec-d) and DexNom's VIctory, fxceless's rendering fixes and adaptations from an AMD fork
> (avatarmanz/VIctory-7900XTX), tuned and extended for an NVIDIA laptop. It is not the upstream Cold Project
> VI (felicienradio/cold-project-vi), whose page inspired this one.

> [!IMPORTANT]
> **This repository contains no game files**: no executable, data or extracted shaders. You need your own copy
> of the game. Not affiliated with or endorsed by the game's developer or publisher.

### From the author

> It runs 24-26 fps, all controls have been mapped,currently using -locallights  
> On the Open world i get about 22-24fps  
> Everything seems to be loading ok  
> I need help to fix volumetric shaders _Tiled (i already know how to fix them but it will take some time)  
> It's running on 12gb vram and 32gb ddr5  
> Currently it uses about 6-8gb on vram and 20-21gb of ddr5  
> it used to use 10-12gb on vram and 27-29gb of ram of ddr5  
> I got a laptop with a rtx 5070 ti capped at 145w and a Intel i9 ultra 275hx  
> Hope this helps anyone, missions are already possible and doesn't crash even after long sessions  
> on menus it goes from 30-32/33fps now its 60 fixed  

the game from **your own legally obtained copy**, on Windows, on the **edupode engine**, our own engine
based on VIctory by Marvisak (whose repository was taken down on 1 Dec 2026): the cgbj build with the VIctory-NVIDIA
lighting and many changes of our own. **No game files are
included.**

### What's new (06/12/2026, 0.3.62)

- **0.3.62:** the save editor **explains every value** (Xbox Game Trainer 1.6.0): pick any value in Everything and it says what it is, what it holds and which tab it belongs to; the save editor and the trainer in **six languages** (English, Português, Français, Español, Deutsch, Italiano); FPS for the players' averages counted only while the game is played (not in the background or on battery).
- **0.3.61:** the **save editor with everything in it** (Xbox Game Trainer 1.5.0): every value of a save in a tree you can search, with the game's names where known; compare two saves to see what a mission changed; a new save made from an open one (a free slot, everything at its most if you want). The **F8 cheats** (money up to $50,000,000 kept in saves, invincible, any car or weapon, teleports, chaos...) are made by edupode and built in as in no other launcher. Runs on the edupode engine, based on VIctory.
- **0.3.60:** more FPS outdoors on every mode (sending to the card on its own thread and a lighter memory watch: 43 ms a frame where it was 47 on our test, no frame generation); 4-6 GB cards (RTX 3050 / 4050 laptops) kept under their memory and the "device removed" with small textures fixed; the shader cache deletes what nothing used for 21 days; the save editor's new tabs (weapons, clothes, cars, bars, progress, map) from Xbox Game Trainer 1.4.0.
- **0.3.59:** F8 is Xbox Game Trainer 1.3.1: a **money cheat** (any amount up to $50,000,000 in your pocket, kept in your saves), explosions that work, and over 20 new cheats (super jump, invisible, no gravity, drunk, bodyguards, unbreakable car, make a car yours, unlock the cars around, the home mailbox and safe in GO TO PLACE...).

- **0.3.58:** Linux and Steam Deck through Proton or Wine, with a Linux launcher (`linux/README.md`); 1440p, 2K and 4K really open the game at that size (as the Series X); the AMD alternative engine downloads again; three new switches in Advanced Tweaks (ask-first, batch trust, scratch blocks: about 9% more FPS driving together).

- **Many more F8 cheats (0.3.54):** in sections (PLAYER, WEAPONS, VEHICLES, TELEPORT, WORLD, CHAOS): any of the game's
  327 vehicles by its name with you in it, any of its 131 weapons or all of them, noclip, teleport to the map waypoint
  or to saved places, your car flipped, boosted or damage-proof, time of day, freeze time, any weather, slow motion,
  cars and people thrown into the air, the area cleared. [docs/CHEATS.md](docs/CHEATS.md).
- **Radeon RX 9000 (0.3.54):** 3 more shaders AMD's compiler crashed on at the start are left out, and a new one is
  written down at its crash and left out from the next start.
- **F8 cheats (0.3.53):** a trainer at the top of the F8 menu: invincible, infinite ammo, infinite stamina, never wanted,
  run speed 1x-2x, heal now, wanted stars, allow weapons; and the game's own cheats (health + armour + car, next weather,
  8 cars, repair my car). What you switch on stays on next time. Keys and limits: [docs/CHEATS.md](docs/CHEATS.md).
- **Mods (0.3.51-0.3.53):** a `mods` folder beside victory.exe for DLL mods, and `cheats.txt` for named values that F8
  lists in its CHEATS section (this repository's has Jason's health). F8's memory search finds a value, sets it or
  freezes it, and **W** shows which instructions write it: [docs/MODS.md](docs/MODS.md).
- **Radeon (0.3.53):** objects that vanished are back (the game's instance lists that do not start on 16 bytes are
  read whole; Whiplash's fix), on by itself on Radeon.
- **Reports (0.3.52):** Numpad 1-9 marks a problem and takes a picture; Report a problem is one window with one Send
  button; Hardware & ID shows FPS by card series and by frame generation, measured only while you play.
- **FPS and starts (0.3.48-0.3.51):** Modest PC and Ultra Low back at 540p, VIctory frame generation up to 4X, the ray
  tracing shaders only with F1's RAY TRACING, the decal defrag and heat haze left out; no more start crash when a
  download manager or antivirus holds a game file open, or on the Radeon RX 9000.

### Earlier on this branch (28/11/2026)

- **The VIctory-NVIDIA fork merged in** ([trustno1-coder/VIctory-NVIDIA](https://github.com/trustno1-coder/VIctory-NVIDIA) and its
  contributors; their commits keep their authors): DLSS Frame Generation and AMD FSR 3 frame generation through NVIDIA
  Streamline, the game's own 30 fps limit lifted (the 60 FPS box), open water without the dark blocks, PS4 and PS5 pads, the Windows 10 runtime.
- **Frame generation on the Play page:** Automatic, NVIDIA Smooth Motion, DLSS Frame Generation (RTX 40/50; RTX 20/30 with
  [MFG Unlocker](https://github.com/dashdogy/MFG-Unlocker), someone else's MIT-licensed mod, fetched only if you pick it),
  FSR 3 (RTX cards, it needs DLSS upscaling) or VIctory 2X. NVIDIA's and AMD's files are fetched from their own GitHub at PLAY.
- **F1 in the game:** a redesigned settings menu (sections, what each setting does); what you change there applies at the next
  PLAY. DLSS and the frame generation multiplier can now be changed in F1 even when the launcher started the game (only
  the frame generation engine and the frame cap stay the launcher's). **F3:** the stats panel, in every build.
- **8 GB cards (0.3.18):** no new textures while the card is past its memory budget; the overflow filled the PC's memory
  and crashed 8 GB / 16 GB RAM PCs a few minutes in.
- **Launcher (0.3.19):** updates swap all files as one piece and roll back if anything fails; Setup shows "Could not
  check" instead of "Not needed" when a check fails; each game's log lists the settings it really used and which F1 changed.
- **Missing game files (0.3.20):** the launcher names a missing DLL of the game (e.g. amd_fidelityfx_loader_xbox.dll)
  before PLAY instead of a bare "code 1", and such a start no longer moves AMD cards to another engine.
- **Launcher (0.3.21):** automatic settings for each PC every time it opens (preset, tested options, the frame
  generation tested on that card); untested options marked EXPERIMENTAL; Players' PCs shows the median FPS per card.
- **Launcher (0.3.22):** a first-start warm-up that crashed is not asked for again (it looped on every start), and
  automatic settings keep each PC's preset instead of picking it again at every opening.
- **Engine (0.3.23):** the title's stop at +0x1dac734 (a component under its FidelityFX setup that did not start)
  is taken as going on without it: the game no longer closes a second in on some PCs; others never reach it.
- **0.3.24:** a launcher outside a source folder always plays the victory.exe its updates install; the title's
  component-start stops are stepped over at three places; logs and reports name the victory.exe that started.
- **0.3.25:** the launcher puts back the victory.exe its own update brought when another one is in place; reports
  list the game's folder (names and sizes) and each game's summary has a line about it.
- **0.3.26:** DLAA runs as DLSS quality (at the output's own size the game ran out of its render-target memory and
  closed a second in); a warning for an incomplete game folder; a language picker with Spanish, translations as files.
- **0.3.27:** the game's own shadows and far detail made lighter on Ultra Low and Modest PC (VIctory-Hydra), and on any
  preset with "Lighter game detail"; Recommended is "Beefy PC mode"; Deutsch, Italiano, Русский; `docs/PLANO.md`, `scripts/report-stats.py`.
- **Less churn:** a list's upload buffers are reused instead of one new buffer per copy (about 700 a second before).
- **Launcher:** themes (Plum, Midnight, Vice, Graphite, Daylight) and a cleaner Play page; the first start of a new
  `victory.exe` warms up and starts again once, by itself.
- The FPS figures below are from before this merge. If Windows Defender removes a freshly built launcher (a `!ml` detection),
  Windows Security, Protection history, **Allow on device** brings it back.

### The edupode engine

The engine every card plays with by default. Measured on the author's RTX 5070 Ti laptop (12 GB, 32 GB RAM):

| | cgbj before | edupode engine |
|---|---|---|
| Video memory | ~12 GB, over the system's budget | **6-8 GB** |
| Textures that fit on the card | ~10,000 | **~40,000** |
| RAM | 27-29 GB | **20-21 GB** |
| Open world | 10-15 FPS | **22-26 FPS** |
| Crowds and fights | 10-15 FPS | **14-17 FPS** |
| Cutscenes / menus | ~26 / 30-33 FPS | **35-38 / 60 FPS** |
| Long sessions | | **missions without crashes** |

## What comes next

The plan, in Portuguese: [docs/PLANO.md](docs/PLANO.md). A world frame here takes 104-120 ms, 68-77 of them preparing
on the processor and 0 waiting for the card, so the next releases go after that: changes measured in other forks and
upstream pull requests, one at a time, each off by default until the players' reports confirm it
(`scripts/report-stats.py`). First measured: `VICTORY_BURY_ASIDE=1`, which lets a thread of its own drop the host
objects the relay used to drop while landing (B1 in the plan). A first measurement said it made things worse, but it averaged in
the 2-3 minutes of loading, which vary from run to run; measured again, it stays off until then.

**0.3.28: every preset brought up to date.** The players' reports showed the graphics card waiting 20-210 ms a frame
on the weak presets, against 0-3 on Beefy PC mode with cards of the same memory. Two old settings were the cause,
measured one at a time on an RTX 5070 Ti laptop: the game's buffers kept off the card (the shaders read them over the
bus) and texture levels made on demand (thousands of textures half loaded for minutes). Ultra Low went from 7.3 to 28.7
FPS, its slowest frames from 6.9 to 24.2, with every texture whole and 1.8 GB less video memory. **0.3.30: far fewer stutters.** The console's memory is mapped in 2 MB sections (`VICTORY_SECTION_MB=2`, RyanCase94,
fxceless #1274, via sagouindupm/Mandy): driving in Beefy PC mode, 5-6 hitches over 150 ms a session instead of
25-88, none of up to 2.4 s, the same FPS. Also in the engine, off until measured, from Mandy:
`VICTORY_GPU_RO_SKIP=1` (mikael-jarvinen, VIctory-NVIDIA #1014) and `VICTORY_DEPTH_PLANE_NOW=1` (invismann,
VIctory-NVIDIA #1018).

**Saw a problem while playing? Mark it** (a beep, and a green RECORDED under the FPS): Numpad 1-9 (or Alt + 1-9) puts the moment into the game's log: 1 something
drawn wrong, 2 textures, 3 low FPS near people, 4 stutter, 5 low FPS driving or flying, 6 sound, 7 controls, 8 stuck or a
mission that fails, 9 anything else. The engine also notes hitches and FPS drops by itself, and the reports count it
all by kind (the launcher's Controls page lists the keys).

**0.3.31-0.3.34: the keys on screen.** Under the FPS, top left: F1 menu, F2 controls, F3 stats, F4 free mouse, F5 tips,
and which keys you have on (on foot, or driving: the game opens in a boat with the keyboard on foot, so press Caps Lock
or F for W to drive). Top right, what each mark key is for (the one just pressed in green); F2 lists every control
there instead, F5 tips for when something does not work. The F3 panel lists the marks too. F4 lets the mouse go and
takes it again, and the blue busy wheel held in the middle of the screen is gone (the window now asks Windows for a
cursor). F1's SAVE AND RESTART NOW restarts the game itself, also with the AMD engine. The launcher checks for updates
in both repositories and says when a 16 GB PC closed the game for lack of memory (RAM plus virtual memory).

**0.3.35-0.3.36:** Caps Lock's light on is driving (a game opened with it on drives the boat with W at once). F1's DLSS,
frame generation and frame rate cap are kept and apply at the next PLAY (the launcher used to leave them out). Game logs
are on by default (see the table below).

**0.3.37:** more CPU cores for everyone, by the PC's logical cores (three quarters, at least 4 left to the game, 2 to 24;
it was half, at most 12, and only with More CPU cores): on an Ultra 9 275HX driving, 24.2 FPS in place of 23.4 and the
slowest tenth of frames 23.6 in place of 19.3. Radeon RX 6000 and newer: AMD Fluid Motion Frames from the Setup page
(AMD's ADLX, experimental, not yet tried on a Radeon by us).

**0.3.38:** F5 is help with the controls, F6 questions and tips (FAQ). On Radeon, AMD Fluid Motion Frames is the automatic
frame generation in place of VIctory 2X (6 of 13 Radeon games with VIctory 2X ended with the card removed); off until the
player turns it on. 20 helper threads of 24 measured worse than 18, so three quarters with 4 left stays.

**0.3.39:** fixed the stop in the first second on laptops with Windows scaling (the corner's list was copied past a
narrower back buffer). The top right list says what F1-F7 do; F7 hides it and shows it again.

**0.3.40:** 0.3.39 with felicienradio's main merged in (hardware averages from its `stats` branch), numbered above the
0.3.39 that repository had published on its own.

**0.3.41:** the stretched "spaghetti" characters of the cutscenes fixed (constant buffers the title writes after
sending are learned and waited for; Jake, AvatarManz #434), about 4 FPS less in them. From VIctory-NVIDIA: wave64
programs folded onto 32-lane hosts (no shader of the opening refused), faces no longer in specks, black or with only
eyes and teeth.

**0.3.42:** F1's RAY TRACING runs the title's ray-traced passes (their pipelines no longer skipped): better light,
about a third fewer FPS. A crash report names the pipelines being made (the RX 9070 XT / 9060 XT stop in AMD's compiler).

**0.3.43:** the F3 panel shows the game's and the PC's CPU, free RAM, commit left, and two-minute graphs of FPS, CPU,
RAM and VRAM (tikD1337).

**0.3.44:** the FPS of 0.3.40 back: the stretched-faces fix (on in 0.3.41-0.3.43) cut FPS in half on many PCs and is
off, F1's FIX STRETCHED FACES turns it on. A DLSS model saved by another launcher ("auto") no longer stops the start.

**0.3.45:** F2, F5 and F6 show their lists with the F3 panel open (it closes) or the FPS line off.

**0.3.46:** PCs under 24 GB of RAM: the copies of the game's memory in the card's own memory (ReBAR, 10 GB+ cards) and
fewer buffers made ahead: up to 1.6 GB less of the PC's memory lent to the card, same picture and FPS.

**0.3.47:** NVIDIA: with Resizable BAR on in the BIOS, the launcher turns it on for victory.exe in the driver by itself.

**0.3.62:** Xbox Game Trainer 1.6.0 (every value explained, six languages); FPS counted only while the game is played; no engine change.

**0.3.61:** Xbox Game Trainer 1.5.0 (the save editor's Everything view, compare, new save from an open one); no engine change.

**0.3.60:** VICTORY_SUBMIT_SPLIT and VICTORY_PORT_GUARD on in every mode (sixmoon 845f2d3; 46.9 -> 44.6 and 46.1 -> 43.3 ms a frame outdoors), Leila's journal and sweep ports (about 1 ms), queues per thread for what waits on the card, small-card budget headroom and upload buffers in the PC's memory (after Darner), shader cache pruning after 21 days, Xbox Game Trainer 1.4.0's save editor.

**0.3.59:** F8 is Xbox Game Trainer 1.3.1 (0.3.58 carried 1.1.1 test 2): money up to $50,000,000 a box in the pocket, kept in saves (the trainer lifts the game's $20,000 load limit before the save loads); working explosions; over 20 new cheats.

**0.3.58:** Linux and Steam Deck (a package with a Linux launcher, through Proton or Wine); 1440p, 2K and 4K open the game at that size (it runs as the Series X there: 4K checked at 3840x2160); the AMD alternative engine downloads again from public copies of the same code; three new switches in Advanced Tweaks (about 9% more FPS driving together on our test); the start stop with outputs larger than the window fixed.

**0.3.57:** every mode in two versions (1 the most FPS, 2 smoother); Advanced Tweaks with any quality, a people-and-traffic slider and the engine's switches explained; a save library; F8 as always, now from [Xbox Game Trainer](https://github.com/edupode/Xbox-game-trainer); fewer people and cars on lighter modes; two crashes fixed.

**0.3.56:** F8's SPAWN VEHICLE no longer freezes the game (the model is loaded first); arm everyone, riot and everyone attacks you in CHAOS (being tested).

**0.3.55:** F8's GIVE ALL WEAPONS no longer closes the game (one weapon at a time, only real weapons).

**0.3.54:** many more F8 cheats: any vehicle or weapon by name, noclip, teleports, your car, time, weather, slow motion,
chaos ([docs/CHEATS.md](docs/CHEATS.md)); 3 more Radeon RX 9000 start crashes fixed, a new one left out after its first crash.

**0.3.53:** a cheats trainer in F8: invincible, infinite ammo and stamina, never wanted, run speed, heal, wanted stars,
the game's own health, weather and car cheats; switches kept for the next game. The full list and keys: [docs/CHEATS.md](docs/CHEATS.md).
Radeon cards: the fix for objects that vanished (Whiplash's), on by itself.

**0.3.52:** a picture with each problem mark (Numpad 1-9), up to 3 in a report, a simpler Report a problem window, FPS by card series
and frame generation on Hardware & ID.

**0.3.51:** FPS back on RTX 30/40 and 8 GB cards (Modest PC and Ultra Low at 540p again, VIctory frame generation up to 4X),
F8 cheats menu (experimental) and mods (docs/MODS.md).

**0.3.50:** no more start crash when a download manager or antivirus holds a game file open, a 3-second PC test picks lighter
settings for slower processors, Modest PC and Ultra Low at 720p on 8 GB cards.

**0.3.49:** the decal defrag and heat haze left out again (more FPS, no smears behind characters), the Radeon RX 9000
start crash fixed (a shader AMD's compiler fails on is skipped), DLSS Frame Generation automatic on RTX 20/30, VIctory 4X on GTX, VIctory 2X-10X on the Play page, the window called "Revamped Julias - VIctory by edupode".

**0.3.48:** the ray tracing shaders skipped again for launchers without their scripts folder (a third of the players: 10.7 ->
15.9 FPS), F1's RAY TRACING only when chosen again, VIctory frame generation 2X-10X on any card, the game found in more
places, an old graphics driver said, Lossless Scaling started with the game for its owners.

## Progress on PortWatch VI's scale

**About 79 %** (27/11/2026: the author's RTX 5070 Ti laptop, and players reporting a steady 30 fps). PortWatch's scale: up to 50 %,
each step needs the one before; beyond that, story, picture, speed and stability share the last 50 points.
Points past 50 are our estimate (PortWatch counts them only with proof, a video).

| Milestone | % | State |
|---|---|---|
| Groundwork, executable, first picture, main menu, in the world | 0-40 | ✅ |
| Playable (you control a character) | 50 | ✅ missions playable |
| Story (17.5 points) | about 3 | ✅ the opening and its missions play through; the rest of the story not played yet |
| Picture (12.5 points) | about 8 | ✅ NVIDIA lighting, water right, night scenes lit; ⏳ ray tracing and the `_Tiled` volumetrics still off |
| Speed (10 points: fps ÷ 30) | about 10 | ✅ players at a steady 30 fps; 22-26 fps in the open world on the author's laptop, 35-38 in cutscenes, 60 in menus |
| Stability (10 points) | about 8 | ✅ long sessions and missions without crashes |

## Download

> Julia's Launcher is made by felicienradio and edupode together; releases come from this repository.

**[Releases](https://github.com/felicienradio/cold-project-vi/releases/latest)**: get `VI-Setup-<version>.exe` and run it.

**Linux and Steam Deck:** get `VIctory-Linux-<version>-x86_64.AppImage` (or the `.tar.gz`) instead; see [Linux and Steam Deck](#linux-and-steam-deck).

[Is it safe?](docs/SAFETY.md) · [Code signing policy](docs/CODE-SIGNING-POLICY.md) · [Privacy](docs/CODE-SIGNING-POLICY.md#privacy)

- **One administrator prompt at the start.** After that the installer does the rest in the background:
  - power mode;
  - virtual memory;
  - Defender's ransomware rule for its folder;
  - the dedicated graphics card for `victory.exe`;
  - Smooth Motion.
- **The launcher opens when it finishes.** It finds your game and prepares the shaders.
- **Nothing to compile:** you don't need Rust or Build Tools.
- **Updates install themselves.** See [What the launcher does](#what-the-launcher-does).

**Bugs:** open an [issue](https://github.com/edupode/cold-project-vi/issues) or post in the **"Send bugs here please"** channel on [Discord](https://discord.gg/648WEXCAsZ); the launcher makes the package and fills the issue in for you (see [Logs and errors](#logs-and-errors)).

### Checking a release

Every program in a release is built by GitHub Actions from this repository's code ([`release.yml`](.github/workflows/release.yml)), never on a PC. Anyone can check that:

1. **The download came from this code:**
   ```powershell
   gh attestation verify "Julias-Launcher.exe" -R felicienradio/cold-project-vi
   ```
2. **The SHA-256 of each file** matches `SHA256SUMS.txt` in the release.
3. **The launcher's source is included:** `launcher-source.zip` sits beside every install. `launcher\build-launcher.cmd` builds it with the C# compiler that ships with Windows.
4. **Each update is signed with edupode's release key.** The launcher installs a file only when the signature and its SHA-256 match ([`Updater.cs`](launcher/Updater.cs)).

## Quick start: Julia's Launcher

1. Get this branch (`git clone`, or **Code → Download ZIP** on GitHub) and build the launcher; it needs nothing
   but Windows:
   ```powershell
   git clone -b edupode https://github.com/edupode/cold-project-vi.git
   cd cold-project-vi
   launcher\build-launcher.cmd
   ```
2. Open **`Julia's Launcher.exe`** and press **⚡ First-time auto-setup** (or the **Setup** page). It installs Rust and the
   C++ Build Tools with winget, builds VIctory with a progress bar, adds the Defender exception (Windows asks
   first), finds your game folder on its own, prepares the shaders, sets Windows to best performance and
   system-managed virtual memory, and turns Smooth Motion on. By hand, the same steps are:
   - **Build VIctory** (once, several minutes);
   - choose your **game folder** (the one with the game's `.exe`);
   - **Prepare shaders** (about 5 minutes; again after each rebuild);
   - press **★ Recommended setup** and **PLAY**.

If Windows says "Access denied", Defender's ransomware rule blocked the new exe. In an administrator
PowerShell: `Add-MpPreference -AttackSurfaceReductionOnlyExclusions "<repo folder>\target"`.

### `git` is not recognized

If PowerShell answers the `git clone` with:

```text
PS C:\Users\Will> git clone -b edupode https://github.com/edupode/cold-project-vi.git
git : The term 'git' is not recognized as the name of a cmdlet, function, script file, or operable program.
```

Git is not installed. Install it, **close and reopen PowerShell**, and run the `git clone` again:

```powershell
winget install --id Git.Git -e --source winget
```

No winget? Download Git from <https://git-scm.com/download/win>, or skip Git: on this page press
**Code → Download ZIP**, extract it and run `launcher\build-launcher.cmd` inside the extracted folder.

<p align="center"><img src="launcher/screenshot.png" alt="Julia's Launcher" width="760"/></p>

The launcher checks your GPU, video memory, RAM, Resizable BAR and Smooth Motion support and sets everything
else. Point at any option to see what it does; **★** marks what was tested on the author's PC. On cards with
less than 10 GB or PCs with less than 24 GB of RAM it picks the **Modest PC** mode.
English by default, **Português** and **Français** in the side bar; this page also in [Português](README.pt.md) and [Français](README.fr.md). `Jogar-Luz.cmd` does the same from a command line
(`Jogar-Luz.cmd tudo`).

### What the launcher does

| | |
|---|---|
| **Play** | Picks a preset from your hardware the first time.<br>**Presets:** Recommended (720p), Fastest and Modest PC (540p), **Ultra Low** (4-6 GB cards, 8-16 GB of RAM), Sharp and Classic cgbj (1080p), **Custom** (your values).<br>**Output:** 1080p, 1440p (2K) or 2160p (4K); the preset's scale applies on top (Recommended at 4K draws 2560x1440 and upscales).<br>A strip shows whether the game, the emulator, the shaders and Windows are ready. A **yellow notice** lists what the game would run without (virtual memory, power, Resizable BAR, the dedicated graphics card, shaders) and opens the fix. |
| **Stuck game** | A VIctory that stopped answering (a crash, an error window) never blocks PLAY: it turns into **CLOSE AND PLAY**, and **Close game** ends it. |
| **Several game executables** | When the game folder has more than one game executable, you choose which one beside the game folder.<br>A broken file (a download that stopped, an encrypted package) is named before PLAY, instead of VIctory's "malformed image". |
| **Loading bar before the game** | Every pipeline earlier sessions drew with is made before the game opens, so there is no stutter the first time you see a place. |
| **Setup** | Every first-run step, checked (✓/✗), with a button that does it, plus **Do everything for me**:<br>Rust, Build Tools, build, AMD engine, Defender, game folder, shaders, power, virtual memory, dedicated graphics card, Smooth Motion, Resizable BAR.<br>**Build** installs what it needs first. If the launcher is not inside the source folder, it downloads the source; this fixes `could not find Cargo.toml in ...\Downloads`. |
| **Resizable BAR** | Checked the way the game sees it (D3D12's GPU upload heaps), not only in the BIOS.<br>The guide covers your motherboard maker's menus, NVIDIA's firmware update for early RTX 30 cards, and Windows 11 24H2.<br>When it cannot be turned on, it says what to do instead, and **I can't turn it on** stops the warning. |
| **Shaders** | Live: shaders translated, pipelines made, the ones that failed, the driver, disk room, the last errors.<br>Two progress bars: **Shaders** (how much of the game's files has been translated) and **Pipelines** (how many are made, also during the loading before each game).<br>**Repair** retries what failed; **Rebuild everything** starts again. |
| **Performance** | The apps holding video memory and RAM; tick them and they close.<br>The video memory reserve and frame generation are set here. |
| **Frame generation** | **RTX 40/50:** NVIDIA Smooth Motion, written into the driver's profile (no NVIDIA App).<br>**RTX 30:** [NVSmooth30](https://github.com/ItsAdeline/NVSmooth30), experimental.<br>**Every other card (GTX 10, RTX 20, AMD with the edupode engine, Intel):** VI frame generation (experimental, off by default) makes a frame between each two of the game's from the pictures alone, at the cost of half a frame of delay. |
| **AMD cards** | They play with the **edupode engine** too, like every card. As an alternative tuned for Radeon there is **[VIctory-Belobug-AMD](https://github.com/Belobug/VIctory-Belobug-AMD) by Belobug** (GPL-3.0; all credit for it is his): pick it in Hardware & ID, and Setup downloads and builds it once. If the edupode engine ends at start twice in a row on a Radeon, the launcher switches to Belobug's on its own and says how to go back. |
| **Advanced Tweaks (Custom)** | Resolution, texture size, buffers, memory guards and FPS clock.<br>**Copy my profile** gives a code (`VI1-...`) to share. Paste a friend's code in the box and **Apply**: it shows what changes first, and a code can only hold these values. |
| **Game saves** | Hardware & ID > **Game saves**: export your save to a zip on the Desktop, or import a friend's (yours are kept in a backup first, in `%LOCALAPPDATA%\VIctory\save-backups`). |
| **Integrated graphics** | Every adapter is read through DXGI. A PC with only integrated graphics (Intel Iris Xe / UHD) gets Ultra Low with the heavy options off and a warning before PLAY: a 4 GB+ graphics card is needed to run well. |
| **Hardware & ID** | Your permanent ID (`VI-XXXX-XXXX`, from PC parts; it stays after reinstalling Windows) with a copy button, your hardware, and the engine choice. |
| **Hardware sharing** | **Off by default.** When on, it sends **only hardware** (graphics card, processor, RAM, motherboard, Windows, disk type), at most once a day, to a write-only database only edupode can read.<br>It never sends logs, options, paths, names or your IP. The page shows exactly what is sent.<br>While it is off, the launcher asks before each game, explaining why it helps; **Don't ask again** ends that. Only the averages are public: [docs/HARDWARE-STATS.md](docs/HARDWARE-STATS.md), updated every 6 hours. |
| **Game logs (sent)** | **On by default** (0.3.35). When the game closes: a summary (hardware, preset, options, how long it ran, how it ended) and the end of its log, the user name taken out of every path, to the same private report box as Send errors, read by edupode and the project's team. Never your files, saves or IP.<br>Shown once before a game, with what is sent and why. Turn it off there or on Hardware & ID: a window says why it helps, and **Turn off anyway** can be pressed after 5 seconds. Anyone who said no before stays off. |
| **Updates** | Checks GitHub when the launcher opens and **every 5 minutes**: the newest release of the repository that carries a signed manifest, whatever branch it was cut from (`main` or `edupode`). A new version installs itself while the game is not running, and only when its signature and SHA-256 match.<br>This, the opt-in hardware report and the game logs are the launcher's only network traffic. |
| **FPS overlay (F3)** | FPS now, the last minute's average (AVG 1M), the whole run's (ALL), the worst half second (LOW), frame time, draws, video memory and RAM. |

### Logs and errors

- **Game logs:** `%LOCALAPPDATA%\VIctory\luz\logs`. `session-*.log` is one file per game; `prepare.log`, `build.log` and `build-amd.log` cover shaders and builds.
- **Launcher errors:** `%TEMP%\vi-launcher-error.txt`.
- **Send errors (GitHub / Discord)** (side bar or Help):
  1. Choose **launcher errors** or **game errors**.
  2. Tick what happened (shaders not rendering, virtual memory not turning on, ...) and write a line.
  3. The launcher puts the right files in a zip on your Desktop, with your user name taken out of every path. It opens the folder and copies a short summary.
  4. Send it:
     - **Send to edupode:** one click. A compact copy (summary, settings, the end of each log, your user name taken out) goes to a private report box on Cloudflare that edupode and the project's team (the collaborators of felicienradio/cold-project-vi) can read, each read recorded; you get the report's number.
     - **Open a GitHub issue:** a new [issue](https://github.com/edupode/cold-project-vi/issues) opens in your browser already filled in (hardware, what you ticked, your words). Drag the zip into it and press **Submit new issue** (a free GitHub account is needed).
     - **Discord:** send the zip in the **"Send bugs here please"** channel on [Discord](https://discord.gg/648WEXCAsZ).

  Nothing is sent by the launcher itself.

## Linux and Steam Deck

There is no native Linux build of the engine: it is Direct3D 12 and Windows APIs throughout. Each release has a Linux
package, as an **AppImage** (`VIctory-Linux-<version>-x86_64.AppImage`), a **`.tar.gz`** or a **`.zip`**: the same
Windows programs, **Julia's Launcher for Linux** (a native window, by edupode) and `play.sh`, which runs the engine
through **Proton or Wine** with **vkd3d-proton** as the Direct3D 12. Its guide, [linux/README.md](linux/README.md), has
the details.

**You need:** your own legally obtained copy of the game; **Proton 9 or newer** (Steam's, GE-Proton or proton-cachyos),
or Wine 9+ with vkd3d-proton; a recent Vulkan driver (Mesa for AMD/Intel, NVIDIA's own driver); the same card and
RAM as on Windows; `vm.max_map_count` of 1048576 (SteamOS, Fedora, Arch and CachyOS already have it); Python 3 with
Tkinter for the launcher's window (zenity dialogs otherwise).

```sh
chmod +x VIctory-Linux-*.AppImage && ./VIctory-Linux-*.AppImage   # Julia's Launcher for Linux
# or, from the tar.gz:
tar -xzf VIctory-Linux-*.tar.gz -C ~/Games && cd ~/Games/VIctory-Linux-*
./play.sh --check                                # what was found, what is missing
./play.sh                                        # Julia's Launcher for Linux
./play.sh --mode UltraLow --game /path/to/game   # the game straight away
```

- **Julia's Launcher for Linux**: your game folder (checked as on Windows), the mode with version 1/2 and Custom, the
  output size, frame generation (VIctory 2X-4X, NVIDIA Smooth Motion on the Linux driver), the F8 cheats, Proton/Wine
  (automatic or your pick), the session's log, Discord and the credits. It uses the Windows launcher's modes and
  starts the game through `play.sh`.
- `play.sh` finds Proton by itself (proton-cachyos first, then GE-Proton, Proton) and keeps everything in
  `~/.local/share/victory-linux`: its own prefix, logs and shader cache.
- The engine finds Wine by itself and uses the settings that are fast and safe there (measured by a Linux tester on
  an RX 9070 XT with proton-cachyos).
- The Windows launcher's window did not open under Wine Mono in our test: on Linux use Julia's Launcher for Linux.
- **Steam Deck (Game Mode):** add the AppImage (or `play.sh`) as a non-Steam game, with no compatibility tool: these
  are Linux programs and pick Proton themselves. Start with Ultra Low.
- **Known limits:** slower than Windows on the same PC (memory bookkeeping goes through Wine); stutters the first
  minutes while vkd3d-proton builds its cache; Smooth Motion through the Windows driver, AMD Fluid Motion Frames and
  NVSmooth30 are Windows driver features. Linux support is new and not yet tested by us on a real GPU or a Deck:
  send your logs.
- Ideas taken, with thanks, from [VIctory-xmem](https://github.com/lobomfz/VIctory-xmem) (lobomfz), the Linux-first
  fork, and [xmem-launcher](https://github.com/k-qno1/xmem-launcher) (k-qno1).

## Which PCs can play

From the smallest PC to the biggest, with what we have actually seen on each one. The **processor** and the
**RAM** limit the game more than the graphics card does. A **dedicated graphics card** is needed: integrated
graphics do not run it.

| PC (smallest → biggest) | Preset | What we saw | State |
|---|---|---|---|
| Integrated graphics only: Intel Iris Xe, Core i5-1334U, 16 GB RAM (laptop) | Ultra Low, heavy options off | The game closes after about a minute: out of video memory, then the GPU stops ("device removed"); the Intel driver refuses many of the game's shaders. Tested 27/11/2026 | ❌ does not run |
| 4-6 GB card, 8-16 GB RAM | Ultra Low (540p, 30 FPS clock) | No report yet | ❓ not tested |
| 6-8 GB card, 16 GB RAM | Modest PC (540p, light) | 8 GB cards ran at about 3 FPS while "Crowds and fights" overfilled video memory; fixed in 0.3.2, not measured since | ⚠️ to measure |
| RTX 3060, 16 GB RAM | Modest PC | 4.6-4.7 FPS in the prison cell (26/11/2026, before the edupode engine); 16 GB of RAM is the limit | ⚠️ very slow |
| RTX 3070 Ti, Core i5-14400F, 16 GB RAM | Modest PC | 4.8 FPS on its first test, 3 in a heavier scene (26/11/2026, before the edupode engine); the card was only busy 60 ms a frame | ⚠️ very slow |
| Radeon RX 6800 (16 GB) | Recommended | The edupode engine stopped at start ("device removed"); the launcher switches to Belobug's AMD engine on its own | ⚠️ with Belobug's engine |
| RTX 5070 Ti laptop (12 GB, 145 W), Core Ultra 9 275HX, 32 GB DDR5 | ★ Recommended (720p → 1080p) | Open world 22-26 FPS, crowds and fights 14-17, cutscenes 35-38, menus 60; 6-8 GB of video memory and ~20 GB of RAM used. Long sessions without a crash | ✅ plays well |
| 12 GB+ card, strong CPU, 32 GB RAM | Sharp (1080p) | No report yet | ❓ not tested |

Some players report a steady 30 FPS, on PCs not named yet. Your PC is not in the table? Turn on **Hardware
sharing** (Hardware & ID) and tell us your FPS on Discord: each report fills a line.

## Modes

| Mode | What it does | RTX 5070 Ti laptop |
|---|---|---|
| **★ Recommended - 720p** (+ ★ crowds and fights: the author's daily setup) | World at 1280x720 + the game's own upscaler to 1080p, texture levels held, 60 FPS clock, borderless | open world 22-26 FPS, crowds 14-17, cutscenes 35+, menus 60 |
| Fastest - 540p | Softer picture, most frames; for slower CPUs | a few FPS more |
| Modest PC - 540p, light | For 6-8 GB cards and 16 GB of RAM: less video memory and RAM | |
| Sharp - 1080p | Full resolution | slower in the open world |
| Classic cgbj | The original cgbj settings | for comparison |

Options: ★ FPS overlay (F3), ★ borderless full screen (test A: 22-24 FPS on the author's PC; needed by Smooth
Motion), ★ the 60 FPS clock, pipelines loaded before the game (new), NVIDIA Smooth Motion, the video memory
reserve, crowds and fights (2 GB of the game's buffers on the card; 12 GB cards and up), anti-stretch (fewer
stretched bodies, slower), rainbow-face fix (slower), fast loading (experimental), ★ more CPU cores (half the cores
copy the game's memory: +1 FPS on the author's PC).

## Controls

Keyboard and mouse are mapped to the Xbox pad (a connected controller replaces them). Click the game window
to capture the mouse (Alt/F1 releases it). **F** enters vehicles and switches W/S to accelerate/brake (high
beep); in aircraft hold **W** (throttle) and **K** (nose up) to take off, **I** for nose down. Full table:
the launcher's Controls tab or [docs/GUIDE-30FPS.md](docs/GUIDE-30FPS.md).

In the game: **F1** settings, **F2** controls, **F3** stats, **F4** free mouse, **F5** help, **F6** questions,
**F7** hides the key list, **F8** cheats ([docs/CHEATS.md](docs/CHEATS.md)), **Numpad 1-9** marks a problem.

## Before and after

| | Before (cgbj on this laptop) | Now (Julia's Launcher, Recommended) |
|---|---|---|
| Menus and map | 30-33 FPS | **60 FPS** |
| Open world | 10-15 FPS | **22-26 FPS** |
| Cutscenes | ~26 FPS | **35-38 FPS** |
| Video memory | ~12 GB (over the system's budget) | **6-8 GB** |
| RAM | 27-29 GB | **20-21 GB** |

## FAQ

**The first cutscene lags a lot.** On the first run the game draws everything for the first time: thousands of
pipelines are made and the textures of the whole scene stream in. It runs at 7-15 FPS there, dropping to 2 now
and then, and then settles at 21-25. Press *Prepare shaders* in the launcher first; each session also prepares
the pipelines it used for the next one, so later runs start much faster.

**Is a controller supported?** Yes, an Xbox controller connected to the PC replaces the keyboard and mouse.

**Can it generate more frames, like DLSS Frame Generation?** Yes, on the Play page: NVIDIA Smooth Motion, DLSS
Frame Generation (RTX 40/50; RTX 20/30 with MFG Unlocker), FSR 3, VIctory frame generation up to 4X, and AMD Fluid
Motion Frames on Radeon. From a base of ~22 FPS generated frames add lag: the real gains still come from the CPU
work per frame.

**Are there cheats?** Yes: **F8** in the game (invincible, infinite ammo, never wanted, the game's own cheats and more).
Money is not one yet: the game keeps it encoded. See [docs/CHEATS.md](docs/CHEATS.md).

**Why black or flat objects even on a strong PC?** Two causes: textures that have not reached the card yet
(the game's memory is copied to the card by the CPU, and video memory runs out: the Performance page and the
video memory reserve help), and the `_Tiled` volumetrics shader, still being fixed (see below).

## Where it stands

- Works: intro, prison, missions, open world, boats; long sessions without crashes.
- Video memory under the system's budget (6-8 GB used on a 12 GB card), ~20 GB of RAM.
- The CPU is the limit: crowds and fights now run at 14-17 FPS (were 10-15), with 6,000-8,000 draws a frame,
  50-90 MB of the game's memory copied and ~10 ms copied back each frame.
- New: copies of textures whose memory the game has already freed are let go at once (about 1 GB of video
  memory sat in them), and VIctory reserves its video memory with Windows.
- `_Tiled` (water volumetrics): off for now (black squares when on). F9 in the recording mode captures a
  frame, which can be replayed on WARP (`VICTORY_REPLAY_WARP=1`) as one wave of 64 and as two of 32 to find
  the instruction where the two disagree. (Fixed: on recent Windows builds D3D12Core swaps a command list's
  method table when it is closed, which made the recorder crash at start.)
- Cheats (F8, 0.3.53): tested at home with one save; outdoors, with Lucia and in later missions still to be checked.
- Ray tracing: only with F1's RAY TRACING (better light, about a third fewer FPS).
- Known problems: stretched bodies for a frame or two ("spaghetti"; F1's FIX STRETCHED FACES, at a cost in FPS),
  rainbow faces now and then, black flickers on characters.

More: [docs/GUIDE-30FPS.md](docs/GUIDE-30FPS.md) (English guide and what each setting does),
[docs/LUZ-24FPS.md](docs/LUZ-24FPS.md) (Portuguese notes), [docs/replay.md](docs/replay.md) (frame recorder).
Earlier upstream notes: [docs/archive/README-upstream.md](docs/archive/README-upstream.md).

---

Maintained by **@edupode** on GitHub: <https://github.com/edupode>

## Legal

No game files are in this repository or in its releases, and nothing extracted from a game: only source code, our own
icon and screenshots of our own launcher. You need your **own legally obtained copy** of the game; this project does not
provide one, help to get one, or bypass any protection. "Xbox" and "Xbox Series" are trademarks of Microsoft; every other
name belongs to its owner. Not affiliated with or endorsed by Microsoft or any game publisher. Rights holders: see
[LEGAL.md](LEGAL.md) to reach us.
