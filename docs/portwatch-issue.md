# Draft: issue for PortWatch VI (4lwayz/portwatch-vi)

Not posted. Paste it as a new issue at https://github.com/4lwayz/portwatch-vi/issues when ready, with the pictures
attached. Everything below is measured by us and labelled as such; PortWatch decides the score.

---

**Title:** Please track the edupode engine (Julia's Launcher) and reassess edupode/anyxboxseries

Hi! AnyXboxSeries is still scored as our old layer from 22 November (PE mapper, shader lifter, sample game). That
code now lives in `Old/`. Since then the repository carries what we actually ship:

- **The edupode engine**: our build of VIctory (Rust, Direct3D 12), from the cgbj build with the VIctory-NVIDIA
  lighting and our own changes; sources in `engine/`, synced every 3 hours from
  https://github.com/edupode/cold-project-vi/tree/edupode.
- **Julia's Launcher** (C#), which sets the engine up per PC (NVIDIA, AMD, Intel, 4 GB cards included):
  63 releases since 27 November, latest 0.3.62 (https://github.com/edupode/cold-project-vi/releases/latest).
- **Xbox Game Trainer**: F8 cheats and a save editor, built into the launcher and usable on other VIctory builds
  (https://github.com/edupode/Xbox-game-trainer).

**GTA VI on it:** loads, boots, menu, world and playable: walking and driving in story mode, with saves. Our
measurement: 23-24 FPS rendered walking outdoors on an RTX 5070 Ti Laptop GPU, no frame generation (8-minute runs,
frames the game rendered, engines alternated). The players who share their hardware report a median of about
12 FPS across 450 PCs (older engines and smaller cards included): https://github.com/edupode/anyxboxseries/blob/main/docs/HARDWARE-STATS.md

**Known issues:** an occasional GPU hang (0x887A0006), some plants and boats drawn neon green, a mid-game crash we
are chasing.

We'd be glad to send a PortWatch Lab report at your settings (4K output from 1440p, no frame generation, a
PresentMon log and 4K screenshots).

Pictures: (attach 3-4 screenshots: the street, a character close up, driving, the F3 panel)

Thanks for the tracker!
