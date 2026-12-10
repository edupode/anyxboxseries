# Julia's Trainer Mod Loader Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Rename Xbox Game Trainer to Julia's Trainer Mod Loader and give it a signed catalog of mods that install on any build, a mod kit, and the first mods.

**Architecture:** The trainer's game plumbing (memory, sites, hooks, natives, image search) moves into `crates/vi-game`, with one shared game-thread hook the trainer and every mod register on. `crates/vi-mod-kit` turns a mod into a DLL that starts alone on every build (or through `victory_mod_init`). The C# launcher gets `Catalog.cs` (no WinForms: catalog, Ed25519, install record) and a Mods window; a `mod-*` tag workflow builds, releases, signs the catalog and announces on Discord.

**Tech Stack:** Rust 2024 (workspace, windows-sys 0.61), C# 5 on .NET Framework 4 built by `csc.exe` (System.Web.Extensions for JSON, System.Numerics for Ed25519), GitHub Actions.

**Spec:** `docs/superpowers/specs/2026-12-09-mod-catalog-design.md`

## Global Constraints

- Shown name: `Julia's Trainer Mod Loader`; exe `JuliasTrainerModLoader.exe`. Unchanged: repo `edupode/Xbox-game-trainer`, `%LOCALAPPDATA%\XboxGameTrainer`, `victory_cheats.dll`, `XBOX_GAME_TRAINER`, mutex names, namespace `XboxGameTrainer`.
- Game exe: `b99f876b74d4a77f03af5f878223b27bd647b5c35a79d5decd9f716504239e93` (1.0.2.1); a mod stays off on any other image.
- Mod folders: `%LOCALAPPDATA%\larp\mods`, `%LOCALAPPDATA%\victory\mods`, and `<engine dir>\mods` for a mod-API-2 engine.
- Catalog: `catalog/mods.json` + `catalog/mods.json.sig` (Ed25519 over the exact bytes), `format` 1, refused if `updated` is older than the cached copy; `file` must start with `https://github.com/edupode/Xbox-game-trainer/releases/download/`.
- Mod id: `^[a-z0-9-]{1,40}$`; file `<id>.dll`; off = `<id>.dll.off`.
- Shared hook mapping: `Local\JuliasTrainerModLoader-GameThread-<pid>`; mod mutex `Local\XboxGameTrainerMod-<id>-<pid>`.
- Discord: `DISCORD_WEBHOOK` secret, `allowed_mentions: {"parse": []}`, message under 2000 characters.
- No game files, nothing from the GDKX. Launcher never needs administrator rights. Never touch a file the record did not write.
- Every task: `cargo test --workspace` and `cargo build --release --workspace` pass; `build.cmd` builds the exe.

## Review Focus

- A mod DLL found by two loaders in one game: only one copy runs (mutex). Test in Task 3.
- The trainer installed first and a mod second, or the other way round: both run off one hook (dispatcher). Test in Task 2.
- A tampered catalog, a replayed older one, or a mod file whose SHA-256 differs: nothing installed, last good copy kept. Test in Task 4.
- A folder already holding a same-named DLL the record does not know: skipped, untouched. Test in Task 4.
- Remove after the player deleted or replaced a copy by hand: that path left alone, record cleaned. Test in Task 4.

---

### Task 1: Rename to Julia's Trainer Mod Loader

**Files:** Modify `launcher/TrainerLauncher.cs`, `launcher/Ui.cs` (window titles), `launcher/SaveEditor.cs` and other `launcher/*.cs` where the name is shown, `crates/victory-cheats/src/lib.rs` (`CREDITS_LINE`), `crates/victory-cheats/src/overlay.rs` (page title), `build.cmd`, `launcher/build.cmd`, `.github/workflows/build.yml`, `README.md`, `README.pt.md`, `CREDITS.md`, `LEGAL.md`, `docs/index.html`, `tests/lang/*.json`.

- [ ] Replace every user-visible "Xbox Game Trainer" with "Julia's Trainer Mod Loader"; keep the Global Constraints' unchanged names; add "formerly Xbox Game Trainer" to the credits line and READMEs.
- [ ] `build.cmd` outputs `JuliasTrainerModLoader.exe`; the workflow uploads and releases that name.
- [ ] Check: `grep -rn "Xbox Game Trainer" launcher crates README*.md docs/index.html` lists only "formerly" lines, comments naming the old project, and the unchanged identifiers. `tests/lang.py` passes. `build.cmd` succeeds.
- [ ] Commit "Rename to Julia's Trainer Mod Loader".

### Task 2: `vi-game`: the game plumbing and one shared game-thread hook

**Files:** Create `crates/vi-game/{Cargo.toml,src/lib.rs,src/mem.rs,src/site.rs,src/hook.rs,src/thread.rs,src/native.rs,src/image.rs}`; modify `crates/victory-cheats/src/{trainer.rs,trainer/more.rs,cheats.rs,standalone.rs}`, `Cargo.toml` (members).

**Interfaces (Produces):**
- `mem::read(at: usize, out: &mut [u8]) -> bool`, `mem::write(at: usize, data: &[u8]) -> bool`, `mem::rd_u32/rd_u64/rd_f32(at) -> Option<_>`.
- `pub struct Site { pub name: &'static str, pub rva: u32, pub bytes: &'static [u8] }`; `site::matches(base: usize, s: &Site) -> bool`.
- `hook::detour(site: usize, len: usize, hook: extern "C" fn()) -> Result<usize, &'static str>` (unsafe), `hook::stub_code(hook: usize, original: &[u8], back: usize) -> Vec<u8>`.
- `thread::GAME_THREAD_SITE: Site` (= the trainer's `CHEAT_PROCESS_PAD_INPUT`); `thread::attach(base: usize, cb: extern "C" fn(*mut c_void), ctx: *mut c_void) -> Result<Attach, &'static str>` where `enum Attach { Installed, Joined }`; `thread::site_ok(base) -> bool` (original bytes, or a jump with the mapping present).
- `native::Native { name, rva, hash }`, `native::call(base, n, args: &mut [u64])`, `native::call_ret(base, n, args, cells) -> [u64; 4]`, `native::fcell(f32) -> u64`, `native::vcells([f32;3]) -> [u64;2]`, `native::handler_ok(base, n) -> bool`.
- `image::find_title(check: impl Fn(usize) -> bool) -> Option<(usize, usize)>` (moved from `standalone.rs`).

- [ ] Tests first (in-crate `#[cfg(test)]`): `stub_code` starts with the 7 pushes and ends with `jmp back`; `site::matches` on a local buffer (match and one-byte mismatch); `vcells([1.0,2.0,3.0])`; `thread::Registry` (the pure part: `register` keeps order, a panicking callback does not stop the next one); `thread::mapping_name(1234) == "Local\\JuliasTrainerModLoader-GameThread-1234"`.
- [ ] Move the code (no behaviour change), add the dispatcher: the installer owns the detour and a `Registry`; the named mapping holds `{ magic: u32 = 0x4A544D4C, version: u32 = 1, register: extern "C" fn(cb, ctx) -> bool }`; a joiner opens the mapping and calls `register`.
- [ ] The trainer registers its `on_game_thread` through `thread::attach`; `title_at` uses `thread::site_ok`.
- [ ] `cargo test --workspace`, `cargo build --release --workspace` pass; commit "vi-game: shared game plumbing and one game-thread hook".

### Task 3: `vi-mod-kit`

**Files:** Create `crates/vi-mod-kit/{Cargo.toml,src/lib.rs,src/ini.rs,src/start.rs}`.

**Interfaces:**
- Consumes Task 2's `thread::attach`, `image::find_title`, `site`.
- Produces `pub struct ModInfo { pub id: &'static str, pub version: &'static str, pub start: fn(&Ctx), pub tick: fn(&Ctx, u64) }`, `pub struct Ctx { pub base: usize, pub size: usize, pub ini: Ini, pub api: Option<&'static ModApi> }`, `Ctx::log(&self, &str)`, `macro_rules! declare_mod { ($info:expr) => ... }` exporting `DllMain` and `victory_mod_init`; `Ini::parse(&str) -> Ini`, `Ini::get_bool/get_f32/get_str(key, default)`; `valid_id(&str) -> bool`; `mutex_name(id, pid) -> String`.

- [ ] Tests: `Ini::parse("a=1\n# x\n b = on \n")` gives `get_bool("b", false) == true`, `get_f32("a", 0.0) == 1.0`; `valid_id("quick-shower")`, not `"../x"`; `mutex_name("doors", 7) == "Local\\XboxGameTrainerMod-doors-7"`; a second `claim("t", pid)` in one process returns false.
- [ ] Implement: thread on attach, 1.5 s wait for `victory_mod_init`, `claim`, `find_title(site_ok)`, 3 s settle, log to `%LOCALAPPDATA%\XboxGameTrainer\mods\<id>\logs\<id>-<secs>-<pid>.log`, read `<id>.ini` beside the loaded DLL, `start` then `tick(now_ms)` from the shared game-thread hook.
- [ ] Tests and builds pass; commit "vi-mod-kit: a mod that starts on any build".

### Task 4: `Catalog.cs` and Ed25519

**Files:** Create `launcher/Catalog.cs`, `launcher/Ed25519.cs`, `tests/CatalogHarness.cs`, `tests/catalog.cmd`, `tools/CatalogTool.cs`, `tools/build.cmd`.

**Interfaces (Produces, C#, namespace `XboxGameTrainer`):**
- `static class Ed25519 { byte[] PublicKey(byte[] seed32); byte[] Sign(byte[] msg, byte[] seed32); bool Verify(byte[] msg, byte[] sig64, byte[] pub32); }` (RFC 8032, System.Numerics.BigInteger).
- `class CatalogMod { Id, Version, Name(lang), Description(lang), Author, License, Source, File, Sha256, Size, GameExe[], MinLauncher, Conflicts[] }`, `class CatalogList { int Format; DateTime Updated; List<CatalogMod> Mods; }`.
- `static class Catalog { CatalogList Parse(string json); bool Check(byte[] json, byte[] sig, byte[][] keys); CatalogList Load(string cacheDir, Func<string, byte[]> fetch, out string why); InstallResult Install(CatalogMod m, byte[] file, IEnumerable<string> folders, string recordPath); string Remove(string id, string recordPath); string SetOn(string id, bool on, string recordPath); List<Installed> Read(string recordPath); }`.
- `CatalogTool.exe keygen|sign|verify|set` (see Task 6).

- [ ] Harness first (`tests/catalog.cmd` builds and runs it; exit code = failures): RFC 8032 test vector 1 (empty message) signs and verifies; one flipped byte fails `Check`; `Load` keeps the cached copy for a bad signature and for an older `updated`; `Install` with a wrong SHA-256 writes nothing; a same-named unknown file is skipped and untouched; a failing third folder rolls back the first two; `Remove` leaves a hand-changed copy and drops it from the record; `SetOn(false)` renames to `.dll.off` and back; a `file` outside our releases is refused; `format: 2` changes nothing.
- [ ] Implement; harness passes; `build.cmd` still builds; commit "Catalog: signed mod list, install record, Ed25519".

### Task 5: The Mods window

**Files:** Create `launcher/ModsForm.cs`; modify `launcher/TrainerLauncher.cs` (a Mods button beside Edit saves, larp detection, injecting enabled mods on builds that load nothing), `launcher/LangData.cs` (the new texts in the six languages).

- [ ] The window as sketched in the spec (list, Install/Remove/Update/On-Off, Refresh, Open folder, buttons disabled while `larp.exe`, `victory.exe` or a game exe runs).
- [ ] `Inject`: after the trainer, every recorded mod that is on, for a `Build.Other` session.
- [ ] `tests/lang.py` passes; `build.cmd` builds; commit "Mods window".

### Task 6: Workflows, keys and the first catalog

**Files:** Create `.github/workflows/mods.yml`, `catalog/mods.json`, `catalog/mods.json.sig`, `catalog/README.md`; modify `.github/workflows/build.yml` (Discord announce on `v*`), `launcher/Catalog.cs` (the public key constant).

- [ ] `CatalogTool keygen` once; the seed goes to the `CATALOG_SIGNING_KEY` secret (stdin, never written in files); the public key into `Catalog.Keys`.
- [ ] `mods.yml` on `mod-*` tags: build `-p <crate>`, release `<id>.dll`, `CatalogTool set` + `sign`, commit `catalog/` to `main`, announce on Discord.
- [ ] `build.yml`: announce `v*` releases on Discord.
- [ ] Commit "Catalog workflow, keys and Discord".

### Tasks 7-9: the mods (each with a short design note at the top of `mods/<id>/README.md` first)

- [ ] **Task 7 `mods/zombies`**: ambient people as zombies (slow shamble, drunk walk, blood), they hear more than they see (noise from sprinting, shooting, the horn), dark held weather, broken stopped cars. Natives from the ScriptHook VI table (rva and cells checked with `native::handler_ok`).
- [ ] **Task 8 `mods/doors`**: every door opens; needs the door system's setter found in the exe first.
- [ ] **Task 9 `mods/quick-shower`**: the `shower` script's wait shortened; needs the script's timing found first.
- [ ] Each: builds, unit tests for its pure logic, logs what it found; marked "needs a game test by edupode" until he plays it.

### Task 10: Save creator

- [x] Read `SaveCreator.cs` and the save harness, pick the concrete improvements, note them in this plan, implement with harness checks.
  Picked (2026-12-09): the name is cleaned (controls and runs of spaces made one, cut to the header's 127 UTF-16 units
  without halving an emoji, a name of only spaces refused); the offered name does not stack " (trainer)" when the
  source was made by the trainer; a source header shorter than the fields written is refused by name, not with an
  index error; the new slot is read back from the disk (not only from memory) before it is moved in, and no staging
  folder is left behind when anything fails. Harness: 11 new checks (72 in all).
