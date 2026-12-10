# Making mods for Julia's Trainer Mod Loader

*Julia's Trainer Mod Loader is by edupode (@edupode). [Português](#português) below.*

A mod is a small DLL written in Rust with the **mod kit** ([`crates/vi-mod-kit`](../crates/vi-mod-kit)). The same DLL
runs on every VIctory build (Julia's Launcher, NV, NV-Next, Foxhound, larp and the rest), on the game's own thread,
next to the F8 cheats and the other mods. The kit finds the game, reads your ini, writes your log and keeps a broken
mod from taking the game down.

## Start in five minutes

1. Install Rust (`rustup`) and clone this repository.
2. Copy [`mods/example`](../mods/example) to `mods/<your-id>` (an id is 1 to 40 of `a-z`, `0-9` and `-`).
3. In its `Cargo.toml` set `name = "mod-<your-id>"` and, under `[lib]`, `name = "<your_id>"` (dashes as underscores).
4. In `src/lib.rs` set the id in `declare_mod!`.
5. `cargo build --release -p mod-<your-id>` gives `target\release\<your_id>.dll`.
6. Rename it `<your-id>.dll` and put it in the mods folder of your build:

| Build | Folder |
|---|---|
| Julia's Launcher 0.3.57+ | the `mods` folder beside its `victory.exe` |
| NV, NV-Next, Foxhound | `%LOCALAPPDATA%\victory\mods` |
| larp | `%LOCALAPPDATA%\larp\mods` |
| any other build | `%LOCALAPPDATA%\victory\mods`, with the trainer open (it puts the DLL in the game) |

7. Start the game. Your log is in `%LOCALAPPDATA%\XboxGameTrainer\mods\<your-id>\logs`; your settings are read from
   `<your-id>.ini` beside the DLL.

## The API

### The mod: `declare_mod!`, `ModInfo`, `Ctx`

```rust
use vi_mod_kit::{Ctx, ModInfo, declare_mod};

declare_mod!(ModInfo { id: "my-mod", version: env!("CARGO_PKG_VERSION"), start, tick });

fn start(ctx: &Ctx) { ctx.log("hello"); }        // once, when the game is found
fn tick(ctx: &Ctx, now_ms: u64) { /* ... */ }    // every frame, on the game thread
```

Both functions run on the game's thread: keep `tick` quick. A panic in either turns your mod off (logged); the game
goes on. One copy of a mod runs per game, even when two loaders find it.

`Ctx` gives you:

| Field / method | What it is |
|---|---|
| `ctx.base`, `ctx.size` | where the game's image is in memory (add an rva to `base` to get an address) |
| `ctx.ini` | your `<id>.ini`: `get_str(key, default)`, `get_f32(key, default)`, `get_bool(key, default)` (`on/off`, `yes/no`, `1/0`, `true/false`) |
| `ctx.log(line)` | a line in your log (and VIctory's log when that engine loaded the mod) |
| `ctx.api` | VIctory's mod API, when the engine loaded the mod (`None` elsewhere) |

### Keys: `vi_mod_kit::keys`

| Item | What it does |
|---|---|
| `vk_from_name("X")` | a key name to its code: letters, digits, `F1`-`F12`, `NUMPAD0`-`9`, `SPACE`, `SHIFT`, `CTRL`, `ALT`, `TAB`, `ENTER`, `MOUSE1`-`5` |
| `held(vk)` | whether the key is down, only while the game's window is in front |
| `Edge` | `edge.pressed(held(vk))` is true once per press |

Read keys from the keyboard like this rather than through the game's input names: those are hashes in GTA VI and
not all of them are known.

### Natives: `vi_mod_kit::natives` and `vi_game::native`

The game's script functions (natives) are called by their address in the exe and checked by their hash first:

```rust
use vi_mod_kit::natives::Checked;
use vi_mod_kit::vi_game::native::{Native, fcell, vcells};

const SET_ENTITY_VELOCITY: Native = Native { name: "SET_ENTITY_VELOCITY", rva: 0x03C1_4F10, hash: 0x9169_2E90_E366_4484 };
const ALL: &[Native] = &[SET_ENTITY_VELOCITY];

let n = Checked::check(ctx.base, ALL);   // in start: each native checked against the running exe
ctx.log(&format!("left out: {:?}", n.missing(ALL)));
let v = vcells([0.0, 0.0, 15.0]);
n.call(&SET_ENTITY_VELOCITY, &mut [h[0], h[1], v[0], v[1]]);   // never called if it did not match
```

| Item | What it does |
|---|---|
| `n.call(&N, args)` | calls it (nothing when it failed the check) |
| `n.yes(&N, args)` | a native returning a BOOL |
| `n.int(&N, args)` / `n.float(&N, args)` | an int / a float |
| `n.vec(&N, args)` | a Vector3 |
| `fcell(f)` | a float as an argument cell |
| `vcells([x, y, z])` | a vector as **two** cells |
| `from_cells(c)` | two cells back to a vector |

**GTA VI is not GTA V.** What changes when you port a GTA V script:

- a Vector3 takes **two** argument cells (x and y in the first, z in the second), not three;
- an entity handle (a ped, a vehicle) takes two cells;
- the natives have other addresses and some other hashes, and many GTA V natives do not exist (no
  `SET_PED_TO_RAGDOLL`, no `CREATE_VEHICLE`, no `SET_EXPLOSIVE_AMMO_THIS_FRAME`);
- weapons are named `weaponspec_...`, input actions are hashes.

Each `Native` needs its name, its rva in the 1.0.2.1 exe and its hash. If you are unsure of one, ask on
[Discord](https://discord.gg/gtaport) or open an issue.

### The world: `vi_game::world`

| Item | What it does |
|---|---|
| `world::player(base)` | the player's ped (an address) |
| `world::peds(base)`, `world::vehicles(base)` | every live ped / vehicle |
| `world::position(ent)` | where it stands, `[x, y, z]` |
| `world::dist2(a, b)` | the squared distance |
| `world::handle(base, ent)` | its script handle (two cells), to pass to natives |
| `world::ambient(base, ent)` | whether it is an ambient one (not a mission's) |
| `world::joaat(name)` | the game's name hash |
| `world::hold_weather(base, joaat("FOGGY"))` | keeps a weather |

### Lower level

`vi_game::mem` (read and write memory without faulting), `vi_game::site` (check the bytes of a game function before
you touch it) and `vi_game::hook::detour` (hook a game function) are there for mods that need them; see
[`mods/doors`](../mods/doors) and [`mods/quick-shower`](../mods/quick-shower).

## Your mod in the catalog

Put a `mod.json` beside `Cargo.toml` (see [`mods/superpowers/mod.json`](../mods/superpowers/mod.json)):

| Field | |
|---|---|
| `id` | the same id as the folder |
| `name`, `description`, `keys` | by language (`en` first, then `pt`, `fr`, `es`, `de`, `it`); `keys` is how to use it, shown in the trainer's **Mods** window |
| `author`, `license`, `source` | you, a free licence (GPL-3.0-or-later like the loader, or MIT), where the code is |
| `game_exe`, `min_launcher`, `conflicts` | the game version, the oldest loader it needs, ids it cannot run with |

Then open a pull request adding `mods/<your-id>` with tests for its logic (`cargo test -p mod-<your-id>`). Once it is
merged, edupode tags `mod-<id>-v<x.y.z>`: the release is built, signed into the catalog, shows up in every trainer's
**Mods** window, and is announced on Discord.

Rules: single player only; never change saves or files without saying so in the description; check the bytes of any
game function you hook; credit the authors of any code you reuse, and the loader: *Julia's Trainer Mod Loader by
edupode*.

---

## Português

Um mod é uma DLL pequena em Rust feita com o **mod kit** (`crates/vi-mod-kit`). A mesma DLL corre em todas as builds,
na thread do jogo, ao lado dos cheats do F8 e dos outros mods.

1. Copia `mods/example` para `mods/<o-teu-id>` e muda o id no `Cargo.toml` e no `declare_mod!`.
2. `cargo build --release -p mod-<o-teu-id>` e põe a DLL na pasta de mods da tua build (tabela acima).
3. O log fica em `%LOCALAPPDATA%\XboxGameTrainer\mods\<id>\logs` e as definições em `<id>.ini` ao lado da DLL.

A API: `declare_mod!` (o mod, `start` uma vez e `tick` a cada frame), `Ctx` (`base`, `ini`, `log`), `keys` (teclas
lidas do teclado só com o jogo à frente), `natives::Checked` (natives verificadas contra o exe, nunca chamadas se não
baterem), `world` (jogador, peds, carros, posições, handles). No GTA VI um Vector3 ocupa **duas** células, as armas
chamam-se `weaponspec_...` e muitas natives do GTA V não existem.

Para entrar no catálogo: um `mod.json` com nome, descrição e teclas por língua (inglês primeiro), um pull request com
`mods/<id>` e testes; depois de aceite, o edupode faz a tag e o mod aparece na janela **Mods** de todos os trainers e
no Discord. Credita os autores do código que reutilizares e o loader: *Julia's Trainer Mod Loader by edupode*.
