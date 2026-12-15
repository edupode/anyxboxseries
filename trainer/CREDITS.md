# Credits

**Julia's Trainer Mod Loader** — made by **[edupode](https://github.com/edupode)**.
If you use this work, or any part of it, credit edupode and link https://github.com/edupode/Xbox-game-trainer.
The credits are part of the program (the F8 page, the overlay, the launcher and the log show them): keep them.
Community: https://discord.gg/gtaport

It is built on:

| Whose | What | License |
|---|---|---|
| [FlyingCarsGTAVI by iMex6K](https://github.com/iMex6K/FlyingCarsGTAVI/tree/186f23daf58a8f0009e0a97c7cb3a37bd083bab3) | Speed-dependent lift and throttle reference for the F8 glider. The Rust controls and physics integration are original to this project. | [MIT](FlyingCars-LICENSE.txt) |
| VIper, of the Whiplash contribution (github.com/Ancient-Souzou/Whiplash-Contribution) | The map of the game's functions the trainer calls (addresses only; each one is checked against its expected bytes before it is ever called) | LGPL |
| rage.tools (github.com/ragetools/rage.tools) | The table of script native handlers for this build (addresses and hashes: facts needed for interoperability) | see their repository |
| ScriptHook VI's NativeDB (github.com/adraenor/scripthook-vi) | Native names and parameter types | CC BY 4.0 |
| VIctory and its forks (felicienradio/cold-project-vi, trustno1-coder/VIctory-NVIDIA, readmet3xt-lab/foxhound) | The engine the trainer runs in, and its mod loader | GPL-3.0-or-later |
| Julia's Launcher (edupode/cold-project-vi, `edupode` branch) | The launcher this one borrows from (the log package, the PC ID), and the mod API version 2 | GPL-3.0-or-later |
| Save Garage, by NotHGM (github.com/NotHGM/save-garage) | Where the money is in a save (the inventory and stats sections) and how a save is checked, which the launcher's save editor follows; the fingerprint the downloaded keys are checked against | GPL-3.0 |
| alfizari (github.com/alfizari/GTA-6-Save-decrypt) | How the save files are encrypted and sealed; the file the save editor downloads the keys from, on the player's click (the keys are not in this program) | see their repository |
| gta6-ps5-to-victory, by Noamb15 (github.com/Noamb15/gta6-ps5-to-victory) | The save container (the header and its checksum, the compressed block, the integrity trailer, the Save Game Header), by way of Save Garage's port | MIT |
| Open Menyoo, by MystifiedSky (github.com/MystifiedSky/Open-Menyoo-dx12), after Menyoo DX12 v3.1.8 by joeplenty (MIT) | The ideas and ped config flag numbers behind NEVER FALL OFF BIKES, SHRUG OFF HITS, GHOST, the wind, hands up / cower and the camera-locked noclip; the trainer calls them through the game's own natives, checked against this build | GPL-3.0 |
| Vice Viewer VI, by rpfexplorer (github.com/rpfexplorer/ViceViewerVI) | The RPF9 archive reader in `tools/rpf9-xbox`, changed to read the Xbox dump | MIT |
| Menyoo DX12 v3.1.8, by joeplenty (github.com/joeplenty/menyoo-dx12) | The addresses of the game functions the 18+ nudity switches call (each checked against this build's bytes) and the list of adult models they keep to | MIT |
