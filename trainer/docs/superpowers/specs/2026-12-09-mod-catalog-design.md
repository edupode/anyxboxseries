# Julia's Trainer Mod Loader: download, install and remove mods on any build

Name: **Julia's Trainer Mod Loader** (edupode, 9 Dec 2026): the whole trainer is renamed ("renomear ele"): the
launcher's window and exe (`JuliasTrainerModLoader.exe`), the F8 page's title, the READMEs and the releases. Kept as
they are, so nothing a player has breaks: the repository edupode/Xbox-game-trainer (GitHub would redirect, but every
launcher already out checks that name for updates), `%LOCALAPPDATA%\XboxGameTrainer`, `victory_cheats.dll`, the
`XBOX_GAME_TRAINER` variable, the mutex names and the C# namespace. The credits say "formerly Xbox Game Trainer".

Date: 9 Dec 2026. Repository: edupode/Xbox-game-trainer (branch `julias-mod-loader`; anyxboxseries' `trainer/` is a
copy synced from it, never edited there). Parts: the launcher (`launcher/`, C#, .NET Framework 4, built by `build.cmd`) and new
Rust crates for mods beside `crates/victory-cheats`.

## Why

edupode wants a catalog of mods for the game that anyone can browse, install and remove, on **any** build of the
game's PC runtime (VIctory and its forks, and every larp build), not only on one launcher's engine. It lives in the
Xbox Game Trainer launcher for now, because the trainer is the one tool every player of every build can use; later
it moves into Julia's Launcher (now felicienradio's, private repo, LarpCity's larp only since 0.4.8).

The first mods planned for it, each with its own design document later, in this order:

1. **Quick shower**: the shower is over in a few seconds.
2. **Every door opens**: also doors that were never meant to (some have no interior behind them; that is accepted).
3. **Zombies**: survival; zombies hear more than they see, so running, shooting or the horn draws the ones near and
   walking slowly does not; broken cars standing on the highway and broken things around, made from what the game
   already has. The ambient people attack when near (the trainer's EVERYONE ATTACKS YOU, `TASK_COMBAT_PED`), dark
   weather held, drunk walk for a shamble.

Also possible as a mod later: sov87's larp-weather-fix (GPL-3.0, same game exe), with credit.

## Goals

- A **Mods** tab in the Xbox Game Trainer launcher: the catalog's mods with name, description, version, author,
  size; **Install**, **Remove**, **Update**, and an on/off switch for an installed mod.
- **Universal**: an installed mod runs on every build we know of (table below) and, through the launcher's existing
  injection, on builds that load nothing themselves.
- The catalog list lives in our repository and is **signed**; every mod file is checked against its SHA-256 before
  it is put anywhere. A new mod or a fixed one needs no new launcher.
- A **mod kit** (Rust crate) every mod is built on, so each mod starts the same way on every build, checks the game
  exe, and stays off when anything does not match.
- The catalog code in the launcher kept apart from its windows, so it can be carried into Julia's Launcher later.

## Non-goals (for this first version)

- Mods by other people. The format allows it later (a pull request adding an entry, its source reviewed and built by
  our workflow), but version 1 lists only ours.
- Settings for each mod inside the launcher. A mod has its own `.ini` beside it and, on our engine, its F8 lines; the
  launcher only has a button that opens the mod's folder.
- Linux. The launcher is Windows only today; nothing here should make Linux harder later.
- A website listing the mods. The catalog file is public on GitHub, which is enough for now.

## Anti-goals (a failure even if it works)

- Anything put in a game folder without its SHA-256 matching the signed catalog.
- A mod that changes the game's files or saves on disk. Mods only change the running game's memory.
- A mod that runs on a game exe it was not made for (a wrong address in another exe crashes or corrupts a save).
- The launcher needing administrator rights.
- Anything from the leaked GDKX, or game files, in the catalog, the mods or their repositories.
- One installed mod running twice in one game (two loaders finding it).

## Where each build loads DLLs from

| Build | Folder it loads every DLL from | What the launcher does |
|---|---|---|
| Julia's Launcher ≤0.4.7 engine (edupode, VIctory based, mod API 2: `victory_mod_api_v2` in its exe) | `mods` beside its `victory.exe` | copy there |
| VIctory NV, NV-Next, Foxhound | `%LOCALAPPDATA%\victory\mods` | copy there |
| Every larp build: LarpCity larp (also Julia's Launcher 0.4.8+), gamingwithhomie larp, larp-amd forks | `<Larp root>\mods`, `<larp.exe dir>\mods` and `%LOCALAPPDATA%\larp\mods` (`LARP_NO_MODS=1` turns it off; `.asi` beside `ViceHook.dll` are left to ViceHook) | copy to `%LOCALAPPDATA%\larp\mods` |
| Any other build | none | injected when the game starts from the launcher (the existing `Inject.Into`) |

So an install copies the mod's `.dll` to `%LOCALAPPDATA%\larp\mods` and `%LOCALAPPDATA%\victory\mods` always, and to
the `mods` folder of every Julia's Launcher engine the launcher knows of (the existing engine search). The same file
can therefore be found by more than one loader in one game: the mod kit takes care of it (one copy runs, see below).

## The catalog file

`catalog/mods.json` in edupode/Xbox-game-trainer, on `main`, with `catalog/mods.json.sig` beside it. The launcher
reads both from `raw.githubusercontent.com`, keeps the last good copy in `%LOCALAPPDATA%\XboxGameTrainer\catalog\`
and uses it when offline.

```json
{
  "format": 1,
  "updated": "2026-12-09T12:00:00Z",
  "mods": [
    {
      "id": "quick-shower",
      "version": "1.0.0",
      "name": { "en": "Quick shower", "pt": "Banho rápido" },
      "description": { "en": "...", "pt": "..." },
      "author": "edupode",
      "license": "GPL-3.0-or-later",
      "source": "https://github.com/edupode/Xbox-game-trainer/tree/mod-quick-shower-v1.0.0/mods/quick-shower",
      "file": "https://github.com/edupode/Xbox-game-trainer/releases/download/mod-quick-shower-v1.0.0/quick-shower.dll",
      "sha256": "…",
      "size": 412345,
      "game_exe": ["b99f876b74d4a77f03af5f878223b27bd647b5c35a79d5decd9f716504239e93"],
      "min_launcher": "1.7.0",
      "conflicts": []
    }
  ]
}
```

- `name` and `description` carry any of the launcher's six languages; English is required, the rest fall back to it.
- `id` is the file name (`<id>.dll`) and never changes; letters, digits and `-` only.
- `game_exe`: the SHA-256 of the game exes the mod was made for. The launcher shows it; the mod itself checks it.
- `min_launcher`: an older launcher shows the mod greyed with "update the launcher".
- `conflicts`: ids that must not be installed together (the zombie mod and the weather fix, if both exist).
- A launcher meeting `format` > 1 shows "update the launcher to see the catalog" and changes nothing.

**Signature.** `mods.json.sig` is an Ed25519 signature of the exact bytes of `mods.json`, made by our release
workflow with a key kept in a GitHub secret of the trainer repository (a new key for the catalog, not Julia's
Launcher's update key, which felicienradio's builds also carry). The public key is a constant in the launcher. A file
that fails the check is not used; the last good copy stays.

**Releases.** Each mod version is a release of the trainer repository tagged `mod-<id>-v<version>`, built by the
workflow from the tagged source (no mod built on a PC and uploaded by hand). The workflow writes the file's SHA-256
and size into `mods.json` and signs it.

## The launcher's Mods tab

What the player sees (sketch):

```
 Mods                                            [Refresh]  catalog of 9 Dec, 3 mods
 ┌───────────────────────────────────────────────────────────────────────────┐
 │ Quick shower 1.0.0 · edupode                         [ On ]  [ Remove ]    │
 │ The shower is over in a few seconds.                                       │
 ├───────────────────────────────────────────────────────────────────────────┤
 │ Every door opens 1.0.0 · edupode                              [ Install ]  │
 │ Opens every door, also ones the game keeps shut.                           │
 ├───────────────────────────────────────────────────────────────────────────┤
 │ Zombies 1.1.0 · edupode            update to 1.2.0  [ Update ] [ Remove ]  │
 └───────────────────────────────────────────────────────────────────────────┘
 Installed to: %LOCALAPPDATA%\larp\mods, %LOCALAPPDATA%\victory\mods, <engine>\mods   [Open folder]
```

- **Install**: download to a temporary file, check size and SHA-256, then copy to every folder in the table. Record
  it in `%LOCALAPPDATA%\XboxGameTrainer\catalog\installed.json` (id, version, sha256, every path written).
- **Remove**: delete every path recorded for it (only those), then its record.
- **Update**: install the new version over the recorded paths.
- **On/off**: off renames each copy to `<id>.dll.off` (no loader loads it); on renames it back.
- A `.dll` in those folders that the record does not know (the player's own, or another tool's) is never touched.
- While a game runs, the tab's buttons are disabled with "close the game first" (the files are locked, and a mod
  changed mid-game would be half old, half new).
- A failed download or a failed check changes nothing and says why.
- The trainer itself (`victory_cheats.dll`) stays where the launcher puts it today; it is not a catalog entry.

## The mod kit

A crate `crates/vi-mod-kit` in the trainer workspace. A mod is a `cdylib` that depends on it and gives the kit its
id, version and what to do once the game is ready. The kit:

1. **Starts on every build.** `DllMain` (process attach) starts a thread. If the engine calls `victory_mod_init`
   (our engine, mod API 2), the mod gets the API table (image, frame call, F8 lines) and the thread's own start stays
   out, as `victory-cheats/src/standalone.rs` does today. Otherwise the thread finds the game's image itself the same
   way the trainer's standalone start does (`find_title`, then a few seconds for the engine to finish patching).
2. **Runs once per game.** A named mutex `Local\XboxGameTrainerMod-<id>-<pid>`: the second copy found by another
   loader returns without doing anything.
3. **Checks the exe.** It only goes on when the image is the exe the mod was made for, by known bytes at known
   places (as `trainer::title_at` does), using sites that nobody hooks: `CHEAT_PROCESS_PAD_INPUT` is detoured by
   whoever runs first (see "One game-thread hook"), so it counts as matching when it holds either the original bytes
   or the shared hook's jump. Otherwise the mod logs why and stays off. The catalog's `game_exe` is information for
   the player (which game the mod was made for); the gate is the bytes, since a mapped and patched image cannot be
   hashed like the file.
4. **Logs** to `%LOCALAPPDATA%\XboxGameTrainer\mods\<id>\logs\`, which the launcher's existing problem report can
   pick up.
5. **Calls the game.** The natives table and the "site" checks (the address plus the bytes expected there) that the
   trainer uses move from `victory-cheats` into a shared crate (`crates/vi-game`) that both the trainer and the mod
   kit depend on, so a mod calls `TASK_COMBAT_PED` exactly as the trainer does. A native whose bytes do not match
   turns off only what needs it.
6. **Settings**: `<id>.ini` beside the DLL (read when the game starts); on our engine also its switches and actions
   in F8.

## One game-thread hook for the trainer and every mod

The trainer calls the game's natives on the game's own thread by detouring the first 7 bytes of
`CHEAT_PROCESS_PAD_INPUT` (`trainer.rs`, `detour(..., on_game_thread)`). A second module patching the same bytes
would break both. So the hook moves into `vi-game` as a shared dispatcher:

- The first module (the trainer or any mod) that finds the original bytes installs the detour and creates a named
  file mapping `Local\JuliasTrainerModLoader-GameThread-<pid>` holding a version number and the address of a
  `register(callback, context)` function in its own code.
- Every later module finds the mapping and registers its callback there instead of patching. Callbacks run on the
  game thread, in the order they registered, each guarded so that a panic in one does not stop the others.
- The trainer uses the dispatcher too. What it does in the game does not change.
- Bytes already patched but no mapping (an older trainer, 1.6.x or before, or someone else's hook): the mod stays off
  and its log says to update Xbox Game Trainer.

## Calls made after the review (edupode can overrule any)

- **Launcher injection.** On a build that loads nothing (the table's last row), the launcher injects every enabled
  mod it installed, right after the trainer and the same way (`Inject.Into`). A `.dll.off` mod is never injected.
- **Engines and larp.** The launcher keeps its one engine as today. larp needs nothing found: every larp build reads
  `%LOCALAPPDATA%\larp\mods`, so installs always go there. A running `larp.exe` is only used to say "larp found" and
  to disable the buttons while it runs.
- **Same name already there.** If `<id>.dll` exists in a folder and is not in the record, that folder is skipped and
  the tab says so; the file is not touched.
- **Partial install.** If any copy fails, the copies already written in this install are deleted and nothing is
  recorded.
- **Remove with a changed file.** A recorded path whose file no longer has the recorded SHA-256 is left alone, the
  tab says so, and the record drops it.
- **Old catalog replayed.** The launcher refuses a signed catalog whose `updated` is older than the copy it already
  has, so nobody can serve an old list pointing to an old, broken mod version.
- **Keys.** The launcher holds a list of catalog public keys (one now). A new key comes with a launcher update, which
  is also how an old key is dropped. The private key is generated once by edupode and kept only as a GitHub secret
  of the trainer repository.
- **File links.** A `file` must be a release download of edupode/Xbox-game-trainer; any other address is refused.
- **Workflow.** A separate job for `mod-*` tags builds only that mod's crate, makes the release, then commits the
  updated and signed `catalog/mods.json` to `main` with the workflow's own token. `min_launcher` is written by hand in
  the mod's crate (`Cargo.toml` metadata) and copied by the workflow.
- **Discord.** Every release (a mod, the launcher, the trainer) is announced in the Discord chat by the workflow,
  through the `DISCORD_WEBHOOK` Actions secret of the repository (set on edupode/Xbox-game-trainer and
  edupode/anyxboxseries, 9 Dec 2026), with `allowed_mentions` empty (never @everyone) and the message under 2000
  characters (edupode's rule).
- **Settings file.** The kit reads `<id>.ini` beside the DLL that was loaded (the copy that runs).

## Where the code goes

- `launcher/Catalog.cs`: reading, checking and caching the catalog, installing, removing, the record. No WinForms.
- `launcher/ModsTab.cs`: the tab, using `Catalog.cs`.
- `launcher/TrainerLauncher.cs`: learn larp builds (a `larp.exe` picked or found: the table's larp row) and add the
  tab.
- `crates/vi-game`: natives, sites and the shared game-thread hook, moved out of `victory-cheats`.
- `crates/vi-mod-kit`: the start described above.
- `mods/<id>/`: each mod's crate.
- `catalog/mods.json`, `catalog/mods.json.sig`.
- `.github/workflows/`: a workflow for `mod-*` tags: build, release, update and sign the catalog.
- `CREDITS.md`: LarpCity's mods loader (where larp looks for mods), and the mods' own credits.

## Risks to check in the game (edupode runs the game)

- Whether the trainer's image search finds the game under larp (larp maps the image its own way). It works on
  VIctory builds; not yet seen under larp. If it does not, the kit needs larp's way, before any mod ships.
- Whether larp's own F10 trainer or ViceHook plugins clash with our mods.
- Windows Defender flagging a new unsigned DLL. The release notes say where to check the SHA-256.

## Decided by edupode

- Option A: the list in our repository, mods downloaded from releases, the list signed (9 Dec 2026).
- The catalog lives in Xbox Game Trainer for now, Julia's Launcher later.
- Universal: install and remove on any build.
- Mods are separate from the trainer and loaded by the builds' mod loaders.

## Left to the builder

- The tab's look within the launcher's existing style (`Ui.cs`).
- The Ed25519 code in C# for .NET Framework 4 (no package manager: a small, reviewed implementation in the
  repository, or Windows' own CNG if it is available on Windows 10 and 11).
- How the shared `vi-game` crate is cut out of `victory-cheats` without changing what the trainer does.
