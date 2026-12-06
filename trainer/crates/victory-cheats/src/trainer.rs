//! The trainer: cheats that ask the game itself (infinite ammo, invincibility, healing, the wanted
//! level, stamina, sprint speed, weapons indoors) instead of writing a number found in memory.
//!
//! The map of the game's functions is VIper's, the trainer of the Whiplash contribution
//! (github.com/Ancient-Souzou/Whiplash-Contribution, `trainer/crates/viper-layout/src/game.rs`, LGPL,
//! for the game's executable, version 1.0.2.1). Only addresses and offsets are taken; the code is ours.
//! Every function used here is compared with the bytes VIper expects before anything is called, so
//! another build of the game turns off only the cheats whose functions moved, instead of crashing.
//!
//! The game's functions are called on the game's own threads: it runs its cheat-input handler
//! (`Cheat_ProcessPadInput`) as a job each time it reads the pad. Its first 7 bytes (position
//! independent) are replaced with a jump to a stub that calls [`on_game_thread`] and then runs them.
//! The F8 menu only asks ([`set`], [`act`]); the asking is done there, one thread at a time.
//!
//! Beyond VIper's:
//! - the switches are remembered in `trainer.txt` in the mods folder and are on again at the next start;
//! - invincibility also gets the player up when downed and keeps the health full, for the hits that skip
//!   the damage multipliers (falls, scripted damage);
//! - never wanted and every other switch are applied again twice a second and on every new player ped
//!   (a death, a change of character), so a mission that resets them does not undo them;
//! - `VICTORY_TRAINER=0` leaves the game's code untouched.

use std::path::{Path, PathBuf};
use std::sync::atomic::{AtomicBool, AtomicU32, AtomicU64, Ordering};
use std::sync::{Mutex, MutexGuard, OnceLock};
use std::time::Instant;

use crate::cheats;

#[derive(Clone, Copy, Debug)]
struct Site {
    name: &'static str,
    rva: u32,
    bytes: &'static [u8],
}

// From VIper's map; the bytes are what each function starts with in 1.0.2.1.
const CHEAT_PROCESS_PAD_INPUT: Site = Site { name: "CHEAT_PROCESS_PAD_INPUT", rva: 0x01BA_E8B0, bytes: &[0x56, 0x57, 0x53, 0x48, 0x83, 0xec, 0x30, 0x8b, 0x35, 0x93, 0x56, 0xe0, 0x08, 0xb1, 0x01, 0x83, 0xce, 0x08, 0xe8, 0x49, 0xea, 0x40, 0x03] };
/// The end of the game's "how much of an item may this container hold" (image+0x2EB6BB0: `mov rax, rdi;
/// vmovaps xmm6, [rsp+0x50]`, rbx = the item's definition hash): patched so cash has no limit. The game keeps
/// $20,000 in a pocket and in the home stash early on, and a save loaded back keeps no more (2 Dec 2026).
const CASH_CAPACITY: Site = Site { name: "CASH_CAPACITY", rva: 0x02EB_6C89, bytes: &[0x48, 0x89, 0xf8, 0xc5, 0xf8, 0x28, 0x74, 0x24, 0x50] };
const FIND_PLAYER_PED: Site = Site { name: "FIND_PLAYER_PED", rva: 0x004B_0330, bytes: &[0x84, 0xc9, 0x75, 0x08, 0x48, 0x8b, 0x05, 0xfd, 0x6a, 0x6a, 0x0a, 0xc3] };
const PED_FROM_ID: Site = Site { name: "PED_FROM_ID", rva: 0x0082_65C0, bytes: &[0x48, 0x8b, 0x15, 0x51, 0x03, 0x39, 0x0a, 0x89, 0xc8, 0x25, 0xff, 0xff, 0x01, 0x00, 0x0f, 0xaf, 0x42, 0x08, 0x48, 0x03, 0x02, 0xc3] };
const PED_SET_DAMAGE_MULTIPLIER: Site = Site { name: "PED_SET_DAMAGE_MULTIPLIER", rva: 0x04BE_3640, bytes: &[0x56, 0x48, 0x83, 0xec, 0x30, 0xc5, 0xf8, 0x29, 0x74, 0x24, 0x20, 0xc5, 0xf8, 0x28, 0xf2, 0x89, 0xd6, 0xe8, 0x5a, 0x9f, 0xff, 0xff, 0x48, 0x85] };
const PED_COMPONENT_32: Site = Site { name: "PED_COMPONENT_32", rva: 0x04ED_A820, bytes: &[0x89, 0xc8, 0x25, 0x00, 0x00, 0x3e, 0x00, 0x3d, 0x00, 0x00, 0x06, 0x00, 0x75, 0x3a, 0x81, 0xe1, 0xff, 0xff, 0x01, 0x00, 0x0f, 0xaf, 0x0d, 0x91] };
const PED_DEATH_STATE: Site = Site { name: "PED_DEATH_STATE", rva: 0x04E2_3950, bytes: &[0x81, 0xe1, 0xff, 0xff, 0x01, 0x00, 0x81, 0xf9, 0xff, 0xff, 0x01, 0x00, 0x74, 0x0c, 0x48, 0x8b, 0x05, 0x73, 0xf8, 0xe0, 0x02, 0x0f, 0xb6, 0x04] };
const PED_REVIVE_DOWNED: Site = Site { name: "PED_REVIVE_DOWNED", rva: 0x02B8_2940, bytes: &[0x56, 0x57, 0x53, 0x48, 0x83, 0xec, 0x20, 0x8b, 0x99, 0x9c, 0x00, 0x00, 0x00, 0x48, 0x89, 0xcf, 0x89, 0xd9, 0xe8, 0xe9, 0x6c, 0x4c, 0x02, 0x48] };
const PED_SET_DOWNED: Site = Site { name: "PED_SET_DOWNED", rva: 0x01FC_7960, bytes: &[0x41, 0x56, 0x56, 0x57, 0x53, 0x48, 0x83, 0xec, 0x48, 0x8b, 0x99, 0x9c, 0x00, 0x00, 0x00, 0x48, 0x89, 0xce, 0x89, 0xd7, 0x89, 0xd9, 0xe8, 0xc5] };
const PED_SET_HEALTH: Site = Site { name: "PED_SET_HEALTH", rva: 0x0191_D9B0, bytes: &[0x56, 0x53, 0x48, 0x83, 0xec, 0x38, 0xc5, 0xf8, 0x29, 0x74, 0x24, 0x20, 0x48, 0x89, 0xce, 0x8b, 0x89, 0x9c, 0x00, 0x00, 0x00, 0x44, 0x89, 0xc3] };
const PED_GET_MAX_HEALTH: Site = Site { name: "PED_GET_MAX_HEALTH", rva: 0x0088_B860, bytes: &[0x56, 0x48, 0x83, 0xec, 0x20, 0x48, 0x89, 0xce, 0x8b, 0x89, 0x9c, 0x00, 0x00, 0x00, 0xe8, 0x0d, 0xc3, 0x52, 0x04, 0x48, 0x85, 0xc0, 0x74, 0x0e] };
const INV_SET_INFINITE_CLIP: Site = Site { name: "INV_SET_INFINITE_CLIP", rva: 0x02EE_5150, bytes: &[0x8a, 0x81, 0xbe, 0x02, 0x00, 0x00, 0x24, 0xfe, 0x08, 0xd0, 0x88, 0x81, 0xbe, 0x02, 0x00, 0x00, 0xc3] };
const INV_SET_INFINITE_AMMO: Site = Site { name: "INV_SET_INFINITE_AMMO", rva: 0x01DB_4130, bytes: &[0x8a, 0x81, 0xbd, 0x02, 0x00, 0x00, 0xf6, 0xd2, 0xc0, 0xe2, 0x04, 0x80, 0xca, 0x0f, 0x0f, 0xb6, 0xd2, 0xd0, 0xc0, 0x41, 0x89, 0xc0, 0x41, 0x80] };
const PED_COMPONENT_15: Site = Site { name: "PED_COMPONENT_15", rva: 0x052D_A260, bytes: &[0x56, 0x48, 0x83, 0xec, 0x50, 0x48, 0x89, 0xce, 0x8b, 0x89, 0x9c, 0x00, 0x00, 0x00, 0xe8, 0x3d, 0x15, 0xc0, 0xff, 0x48, 0x85, 0xc0, 0x74, 0x06] };
const INVENTORY_GET: Site = Site { name: "INVENTORY_GET", rva: 0x050A_B0D0, bytes: &[0x48, 0x83, 0xec, 0x28, 0xe8, 0x17, 0x00, 0x00, 0x00, 0x48, 0x85, 0xc0, 0x74, 0x09, 0x48, 0x8b] };
const PED_SET_CONFIG_FLAG: Site = Site { name: "PED_SET_CONFIG_FLAG", rva: 0x0126_7370, bytes: &[0x56, 0x57, 0x55, 0x53, 0x48, 0x83, 0xec, 0x28, 0x8b, 0xa9, 0x9c, 0x00, 0x00, 0x00, 0x48, 0x89, 0xcf, 0x44, 0x89, 0xc3, 0x89, 0xd6, 0x89, 0xe9] };
const PED_INFINITE_STAMINA: Site = Site { name: "PED_INFINITE_STAMINA", rva: 0x0197_1320, bytes: &[0x48, 0x83, 0xec, 0x28, 0x48, 0x83, 0xe1, 0xf0, 0x8b, 0x89, 0x9c, 0x00, 0x00, 0x00, 0xe8, 0x4d, 0x4f, 0x58, 0x03, 0x48, 0x85, 0xc0, 0x74, 0x18] };
const PED_COMPONENT_51: Site = Site { name: "PED_COMPONENT_51", rva: 0x04DA_6540, bytes: &[0x89, 0xc8, 0x25, 0x00, 0x00, 0x3e, 0x00, 0x3d, 0x00, 0x00, 0x06, 0x00, 0x75, 0x3a] };
const WANTED_COMPONENT: Site = Site { name: "WANTED_COMPONENT", rva: 0x00D0_1E10, bytes: &[0x89, 0xc8, 0x25, 0x00, 0x00, 0x3e, 0x00, 0x3d, 0x00, 0x00, 0x06, 0x00, 0x75, 0x23, 0x81, 0xe1, 0xff, 0xff, 0x01, 0x00, 0x0f, 0xaf, 0x0d, 0xa1] };
const WANTED_CLEAR_FOR_PLAYER: Site = Site { name: "WANTED_CLEAR_FOR_PLAYER", rva: 0x03EB_8530, bytes: &[0x56, 0x57, 0x48, 0x83, 0xec, 0x28, 0x48, 0x85, 0xc9, 0x74, 0x42, 0x8b, 0xb9, 0x9c, 0x00, 0x00, 0x00, 0x48, 0x89, 0xce, 0x89, 0xf9, 0xe8, 0x95] };
const WANTED_SET_LEVEL: Site = Site { name: "WANTED_SET_LEVEL", rva: 0x0236_7480, bytes: &[0x41, 0x57, 0x41, 0x56, 0x41, 0x55, 0x41, 0x54, 0x56, 0x57, 0x55, 0x53, 0x48, 0x81, 0xec, 0xd8, 0x01, 0x00, 0x00, 0x48, 0x89, 0xce, 0x85, 0xd2] };
const WANTED_SET_MAX_LEVEL: Site = Site { name: "WANTED_SET_MAX_LEVEL", rva: 0x0582_F080, bytes: &[0x56, 0x57, 0x48, 0x83, 0xec, 0x28, 0x89, 0x0d, 0x40, 0x16, 0x7f, 0x04, 0x83, 0xf9, 0x06, 0x7c, 0x13, 0x8b, 0x0d, 0x25, 0x5c, 0x61, 0x04, 0x89] };
const WANTED_LEVEL_READ: Site = Site { name: "WANTED_LEVEL_READ", rva: 0x009B_1440, bytes: &[0x56, 0x57, 0x53, 0x48, 0x83, 0xec, 0x20, 0x48, 0x89, 0xce, 0x8b, 0x89, 0x28, 0x5f, 0x00, 0x00, 0x89, 0xd7, 0x8b, 0x9e, 0x2c, 0x5f, 0x00, 0x00] };
const WANTED_IGNORE_READ: Site = Site { name: "WANTED_IGNORE_READ", rva: 0x000E_A540, bytes: &[0x85, 0xd2, 0x75, 0x19, 0x8b, 0x41, 0x14, 0x83, 0xe0, 0x20, 0x0b, 0x81, 0x38, 0x5f, 0x00, 0x00, 0x75, 0x0f, 0x83, 0xb9, 0x40, 0x5f, 0x00, 0x00] };
const ENTITY_TO_SCRIPT_HANDLE: Site = Site { name: "ENTITY_TO_SCRIPT_HANDLE", rva: 0x002A_6520, bytes: &[0x41, 0x56, 0x56, 0x57, 0x53, 0x48, 0x83, 0xec, 0x38, 0xc5, 0xf8, 0x57, 0xc0, 0x48, 0x89, 0xd6] };
const PED_SET_WEAPONS_ENABLED: Site = Site { name: "PED_SET_WEAPONS_ENABLED", rva: 0x04AA_44C0, bytes: &[0x53, 0x48, 0x83, 0xec, 0x30, 0x48, 0x8b, 0x01, 0x48, 0x8b, 0x49, 0x08, 0x48, 0x89, 0x44, 0x24] };

// The game's own cheat effects (found 30/11/2026 from the jump table at image+0x63B6D10 that the cheat
// handler's confirmation runs, one entry per cheat id): 2 health, armour and repair; 3 and 4 a wanted star
// up and down; 6 the next weather; 7 to 15 a vehicle each; 0 and 1 one function (not named yet), 5 a bare ret.
// The 62 cheats of the final game are not in this build's code (docs/GAME-CHEATS.md). Called here without
// the handler, so only the health one marks the profile's "cheats used" (it does that itself).
const GAME_CHEAT_HEALTH: Site = Site { name: "GAME_CHEAT_HEALTH", rva: 0x030119E0, bytes: &[0x56, 0x57, 0x53, 0x48, 0x83, 0xec, 0x20, 0x48, 0x8b, 0x35, 0x4a, 0x54, 0xb4, 0x07, 0x48, 0x85, 0xf6, 0x74, 0x0f, 0x8b, 0x8e, 0x9c, 0x00, 0x00] };
const WANTED_UP: Site = Site { name: "WANTED_UP", rva: 0x02367300, bytes: &[0x41, 0x57, 0x41, 0x56, 0x41, 0x55, 0x41, 0x54, 0x56, 0x57, 0x55, 0x53, 0x48, 0x83, 0xec, 0x58, 0x48, 0x85, 0xc9, 0x0f, 0x84, 0x54, 0x01, 0x00] };
const WANTED_DOWN: Site = Site { name: "WANTED_DOWN", rva: 0x02367CB0, bytes: &[0x41, 0x57, 0x41, 0x56, 0x41, 0x55, 0x41, 0x54, 0x56, 0x57, 0x55, 0x53, 0x48, 0x83, 0xec, 0x58, 0x48, 0x85, 0xc9, 0x0f, 0x84, 0x3e, 0x01, 0x00] };
const WEATHER_NEXT: Site = Site { name: "WEATHER_NEXT", rva: 0x023720A0, bytes: &[0x56, 0x57, 0x53, 0xc5, 0xfa, 0x10, 0x05, 0xed, 0x40, 0x7d, 0x08, 0xc5, 0xfa, 0x10, 0x0d, 0x29, 0x4e, 0xc5, 0x03, 0x31, 0xc0, 0x4c, 0x8d, 0x1d] };
const CHEAT_SPAWN_VEHICLE: Site = Site { name: "CHEAT_SPAWN_VEHICLE", rva: 0x03011D30, bytes: &[0x56, 0x48, 0x81, 0xec, 0xe0, 0x07, 0x00, 0x00, 0xc5, 0xf8, 0x29, 0xb4, 0x24, 0xd0, 0x07, 0x00, 0x00, 0x48, 0x8d, 0x74, 0x24, 0x2c, 0x45, 0x31] };
const VEHICLE_REQUEST_FIX: Site = Site { name: "VEHICLE_REQUEST_FIX", rva: 0x01D1B1C0, bytes: &[0x56, 0x48, 0x83, 0xec, 0x20, 0x48, 0x89, 0xce, 0x8b, 0x89, 0x9c, 0x00, 0x00, 0x00, 0xe8, 0x6d, 0xe4, 0x32, 0x03, 0x48, 0x85, 0xc0, 0x74, 0x08] };
/// The game's cheat-effect table: one function address per cheat id (0..16), what its handler runs.
const CHEAT_TABLE: u32 = 0x063B_6D10;
/// In the health cheat: `mov rdi, [rip+X]`, X = [`PLAYER_VEHICLE`].
const PLAYER_VEHICLE_READ: Site = Site { name: "PLAYER_VEHICLE_READ", rva: 0x03011A91, bytes: &[0x48, 0x8b, 0x3d, 0x30, 0x46, 0xb6, 0x07] };
/// The player's vehicle (the one in, or the last one), what the health cheat repairs.
const PLAYER_VEHICLE: u32 = 0x0AB7_60C8;
/// The models the game's vehicle cheats spawn, in their order (ids 8..15; id 7 is the first again).
pub const CHEAT_CARS: [u64; 8] = [
    0x1D27_91CE_E56C_976B,
    0x3B9B_283A_5603_D341,
    0x4E86_41A5_68EE_2D15,
    0x71C4_65A1_4056_5342,
    0xC39F_87F8_ECBD_A3FB,
    0x76E8_A9BA_E0C0_7D92,
    0x53B4_CEE6_BF57_A0AC,
    0x10D3_23D5_55AC_74DB,
];

/// Globals, each pinned by a site above (the instruction that reads it is in its bytes).
const LOCAL_PLAYER_PED: u32 = 0x0AB5_6E38; // FIND_PLAYER_PED
const PED_POOL: u32 = 0x0ABB_6918; // PED_FROM_ID
const WANTED_MAX_LEVEL_GLOBAL: u32 = 0x0A02_06CC; // WANTED_SET_MAX_LEVEL

/// The ped's ECS entity id.
const ENTITY_ID: usize = 0x9C;
/// Entity pool: storage, u32 stride, u32 capacity, flags pointer (bits 17..26: the generation), live mask.
const POOL_STORAGE: usize = 0x00;
const POOL_STRIDE: usize = 0x08;
const POOL_CAPACITY: usize = 0x0C;
const POOL_FLAGS: usize = 0x28;
const POOL_LIVE_MASK: usize = 0x30;
const POOL_GENERATION: u32 = 0x07FE_0000;
/// Damage multipliers: block pointer in ped component 32, then one `f32` per type.
const DAMAGE_BLOCK: usize = 0x110;
const DAMAGE_FIRST: usize = 0xE4;
const DAMAGE_STRIDE: usize = 12;
const DAMAGE_TYPES: usize = 19;
const DOWNED: u8 = 4;
const DYING: u8 = 5;
const INVENTORY_QUERY: usize = 0x190;
const COMP15_FLAGS: usize = 0x15D4;
const COMP15_INFINITE_CLIP: u32 = 0x800;
const CONFIG_FLAG_INFINITE_STAMINA: u32 = 540;
const PLAYER_RUN_MULTIPLIER: usize = 0x1C0;
const WANTED_CURRENT_LEVEL: usize = 0x5F2C;
const WANTED_FLAGS: usize = 0x14;
const WANTED_IGNORE_CRIMES: u32 = 0x20;
const WANTED_MAX: u32 = 6;

/// How often the switches are applied again (and on every new player ped).
const KEEP_MS: u64 = 500;

/// A switch the trainer holds on.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Switch {
    Invincible,
    InfiniteAmmo,
    InfiniteStamina,
    NeverWanted,
}

impl Switch {
    pub const ALL: [Switch; 4] = [Switch::Invincible, Switch::InfiniteAmmo, Switch::InfiniteStamina, Switch::NeverWanted];

    /// Its word in `trainer.txt` and in the watch file's `trainer` command.
    pub fn word(self) -> &'static str {
        match self {
            Switch::Invincible => "invincible",
            Switch::InfiniteAmmo => "infinite_ammo",
            Switch::InfiniteStamina => "infinite_stamina",
            Switch::NeverWanted => "never_wanted",
        }
    }

    pub fn label(self) -> &'static str {
        match self {
            Switch::Invincible => "INVINCIBLE",
            Switch::InfiniteAmmo => "INFINITE AMMO",
            Switch::InfiniteStamina => "INFINITE STAMINA",
            Switch::NeverWanted => "NEVER WANTED",
        }
    }

    fn needs(self) -> &'static [Site] {
        match self {
            Switch::Invincible => &[PED_SET_DAMAGE_MULTIPLIER, PED_COMPONENT_32],
            Switch::InfiniteAmmo => &[INVENTORY_GET, INV_SET_INFINITE_CLIP, INV_SET_INFINITE_AMMO, PED_COMPONENT_15],
            Switch::InfiniteStamina => &[PED_SET_CONFIG_FLAG, PED_INFINITE_STAMINA],
            Switch::NeverWanted => &[WANTED_COMPONENT, WANTED_CLEAR_FOR_PLAYER, WANTED_SET_MAX_LEVEL, WANTED_IGNORE_READ, WANTED_LEVEL_READ],
        }
    }

    fn index(self) -> usize {
        self as usize
    }
}

/// Something done once.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Action {
    /// Full health, getting the player up first when downed.
    Heal,
    /// The wanted level set (0 clears it, as the game's clear-wanted command).
    Wanted(u32),
    /// Lets the player hold weapons where the game's scripts put them away (at home).
    AllowWeapons,
    /// The game's own health cheat: health, armour, the player's vehicle repaired, fire put out.
    GameHealth,
    /// One wanted star up (true) or down, as the game's cheats do.
    WantedStep(bool),
    /// The next weather, as the game's weather cheat.
    NextWeather,
    /// One of [`CHEAT_CARS`] beside the player, as the game's vehicle cheats.
    SpawnCar(u8),
    /// The player's vehicle (the one in, or the last one) repaired, as the health cheat does.
    RepairCar,
    /// Any vehicle or weapon, teleports, the vehicle, the world ([`more`]).
    More(more::Ask),
    /// One entry of the game's cheat-effect table (`image+0x63B6D10`), as its handler runs it (the watch
    /// file's `trainer gamecheat <n>`, to find what entries 0, 1 and 5 do).
    GameCheatEntry(u8),
    /// An item and a count, as a pickup (the watch file's `trainer additem`).
    AddItem(u32, i32),
}

impl Action {
    fn needs(self) -> &'static [Site] {
        match self {
            Action::Heal => &[PED_DEATH_STATE, PED_REVIVE_DOWNED, PED_SET_DOWNED, PED_SET_HEALTH, PED_GET_MAX_HEALTH],
            Action::Wanted(0) => &[WANTED_CLEAR_FOR_PLAYER],
            Action::Wanted(_) => &[WANTED_SET_LEVEL],
            Action::AllowWeapons => &[ENTITY_TO_SCRIPT_HANDLE, PED_SET_WEAPONS_ENABLED],
            Action::GameHealth => &[GAME_CHEAT_HEALTH],
            Action::WantedStep(true) => &[WANTED_UP, WANTED_COMPONENT],
            Action::WantedStep(false) => &[WANTED_DOWN, WANTED_COMPONENT],
            Action::NextWeather => &[WEATHER_NEXT],
            Action::SpawnCar(_) => &[CHEAT_SPAWN_VEHICLE],
            Action::RepairCar => &[VEHICLE_REQUEST_FIX, PLAYER_VEHICLE_READ],
            Action::More(a) => a.needs(),
            Action::GameCheatEntry(_) => &[GAME_CHEAT_HEALTH],
            Action::AddItem(..) => &[INVENTORY_GET],
        }
    }
}

/// Run speed: the same functions as nothing else, ped component 51.
const RUN_NEEDS: &[Site] = &[PED_COMPONENT_51];
/// What every cheat needs: the local player and the ped pool.
const PLAYER_NEEDS: &[Site] = &[FIND_PLAYER_PED, PED_FROM_ID];
pub const RUN_SPEEDS: [f32; 4] = [1.0, 1.25, 1.5, 2.0];

static WANT: [AtomicBool; 4] = [const { AtomicBool::new(false) }; 4];
/// The run speed asked for, as `f32` bits.
static RUN: AtomicU32 = AtomicU32::new(0x3F80_0000);
/// A switch changed: apply at the next call instead of within `KEEP_MS`.
static DIRTY: AtomicBool = AtomicBool::new(false);
static HOOKED: AtomicBool = AtomicBool::new(false);
static CALLS: AtomicU64 = AtomicU64::new(0);
static LAST_CALL_MS: AtomicU64 = AtomicU64::new(0);
static HAS_PLAYER: AtomicBool = AtomicBool::new(false);
/// The player's wanted level as last seen, `u32::MAX` while unknown.
static WANTED_SEEN: AtomicU32 = AtomicU32::new(u32::MAX);
/// The functions whose bytes did not match (filled once, at install).
static BROKEN: OnceLock<Vec<&'static str>> = OnceLock::new();
static FILE: OnceLock<PathBuf> = OnceLock::new();
static ACTIONS: Mutex<Vec<Action>> = Mutex::new(Vec::new());

/// What the hook last saw, for the watch file's `trainer` answer.
struct Seen {
    wanted: String,
    ammo: String,
}
static SEEN: Mutex<Seen> = Mutex::new(Seen { wanted: String::new(), ammo: String::new() });
static NOTE: Mutex<String> = Mutex::new(String::new());

fn lock<T>(m: &Mutex<T>) -> MutexGuard<'_, T> {
    m.lock().unwrap_or_else(|e| e.into_inner())
}

fn now_ms() -> u64 {
    static START: OnceLock<Instant> = OnceLock::new();
    START.get_or_init(Instant::now).elapsed().as_millis() as u64
}

fn base() -> usize {
    cheats::image().0
}

fn works(sites: &[Site]) -> bool {
    BROKEN.get().is_some_and(|broken| sites.iter().chain(PLAYER_NEEDS).all(|s| !broken.contains(&s.name)))
}

/// Whether the title's image is mapped at `base`: the game's cheat-input handler is where VIper's map says,
/// as it is before anyone hooked it (found by the DLL's own search when no engine hands the image over).
pub(crate) fn title_at(base: usize) -> bool {
    site_matches(base, &CHEAT_PROCESS_PAD_INPUT)
}

fn site_matches(base: usize, s: &Site) -> bool {
    let mut b = vec![0u8; s.bytes.len()];
    cheats::read(base + s.rva as usize, &mut b) && b == s.bytes
}

// --- What the menu asks -------------------------------------------------------------------------

pub fn is_on(s: Switch) -> bool {
    WANT[s.index()].load(Ordering::Relaxed)
}

/// Whether the game build has what the switch needs (false before [`install`]).
pub fn available(s: Switch) -> bool {
    works(s.needs())
}

pub fn action_available(a: Action) -> bool {
    works(a.needs())
}

pub fn run_available() -> bool {
    works(RUN_NEEDS)
}

pub fn set(s: Switch, on: bool) {
    WANT[s.index()].store(on, Ordering::Relaxed);
    DIRTY.store(true, Ordering::Relaxed);
    save();
}

pub fn run_speed() -> f32 {
    f32::from_bits(RUN.load(Ordering::Relaxed))
}

pub fn set_run_speed(m: f32) {
    RUN.store(m.clamp(1.0, 2.0).to_bits(), Ordering::Relaxed);
    DIRTY.store(true, Ordering::Relaxed);
    save();
}

/// The next of [`RUN_SPEEDS`] (`by` = 1) or the one before (-1).
pub fn next_run_speed(by: isize) -> f32 {
    let now = run_speed();
    let i = RUN_SPEEDS.iter().position(|&s| (s - now).abs() < 0.01).unwrap_or(0) as isize;
    let n = RUN_SPEEDS.len() as isize;
    RUN_SPEEDS[((i + by) % n + n) as usize % RUN_SPEEDS.len()]
}

pub fn act(a: Action) {
    lock(&ACTIONS).push(a);
}

pub fn wanted_seen() -> Option<u32> {
    let w = WANTED_SEEN.load(Ordering::Relaxed);
    (w != u32::MAX).then_some(w)
}

/// What the last action said (for the menu's note), taken.
pub fn take_note() -> Option<String> {
    let mut n = lock(&NOTE);
    (!n.is_empty()).then(|| std::mem::take(&mut *n))
}

fn note(text: String) {
    tracing::warn!("trainer: {text}");
    *lock(&NOTE) = text.to_ascii_uppercase();
}

/// One word on how the trainer stands, for the menu's header.
pub fn status() -> &'static str {
    if std::env::var_os("VICTORY_TRAINER").is_some_and(|v| v == "0") {
        return "OFF (VICTORY_TRAINER=0)";
    }
    let Some(broken) = BROKEN.get() else { return "NOT STARTED" };
    if PLAYER_NEEDS.iter().chain([&CHEAT_PROCESS_PAD_INPUT]).any(|s| broken.contains(&s.name)) {
        return "OTHER GAME VERSION";
    }
    if !HOOKED.load(Ordering::Relaxed) {
        return "COULD NOT HOOK";
    }
    if CALLS.load(Ordering::Relaxed) == 0 || now_ms().saturating_sub(LAST_CALL_MS.load(Ordering::Relaxed)) > 3000 {
        return "WAITING FOR THE GAME";
    }
    if !HAS_PLAYER.load(Ordering::Relaxed) {
        return "NO PLAYER YET";
    }
    "READY"
}

/// `trainer <switch> on|off`, `trainer run <speed>`, `trainer heal`, `trainer wanted <n>`,
/// `trainer weapons`, `trainer` alone: what the watch file runs (`cheatwatch::commands`).
pub fn command(words: &[&str]) -> String {
    match words {
        [] => {}
        ["heal"] => act(Action::Heal),
        ["weapons"] => act(Action::AllowWeapons),
        ["gameheal"] => act(Action::GameHealth),
        ["weather"] => act(Action::NextWeather),
        ["repair"] => act(Action::RepairCar),
        ["star", "up"] => act(Action::WantedStep(true)),
        ["star", "down"] => act(Action::WantedStep(false)),
        ["car", n] => match n.parse::<u8>() {
            Ok(n) if (1..=CHEAT_CARS.len() as u8).contains(&n) => act(Action::SpawnCar(n - 1)),
            _ => return "trainer: car 1..8".to_owned(),
        },
        ["noclip", how] => more::set(more::Toggle::Noclip, *how == "on"),
        ["freeze", how] => more::set(more::Toggle::FreezeClock, *how == "on"),
        ["carproof", how] => more::set(more::Toggle::CarNoDamage, *how == "on"),
        ["slow"] => more::step_slow(1),
        ["allweapons"] => act(Action::More(more::Ask::GiveAllWeapons)),
        ["waypoint"] => act(Action::More(more::Ask::ToWaypoint)),
        ["goto", x, y] => match (x.parse::<i32>(), y.parse::<i32>()) {
            (Ok(x), Ok(y)) => act(Action::More(more::Ask::GoTo(x, y))),
            _ => return "trainer: goto <x> <y> (whole metres)".to_owned(),
        },
        ["density", p] => match p.parse::<u32>() {
            Ok(p) if p <= 100 => {
                more::set_density(p as f32 / 100.0);
                return format!("trainer: people and traffic at {p}%");
            }
            _ => return "trainer: density 0..100".to_owned(),
        },
        ["place", n] => match n.parse::<usize>() {
            Ok(n) if n >= 1 => act(Action::More(more::Ask::GoPlace(n - 1))),
            _ => return "trainer: place 1..".to_owned(),
        },
        ["ahead"] => act(Action::More(more::Ask::Ahead)),
        ["save"] => act(Action::More(more::Ask::SavePlace)),
        ["flip"] => act(Action::More(more::Ask::Flip)),
        ["boost"] => act(Action::More(more::Ask::Boost)),
        ["arm"] => act(Action::More(more::Ask::ArmEveryone)),
        ["riot"] => act(Action::More(more::Ask::Riot)),
        // An instruction of the title's image watched as it runs (tests): `trainer watchexec cee38c rbx` logs each
        // different value of that register with all the others and the stack.
        ["watchexec", off, reg] => match (usize::from_str_radix(off.trim_start_matches("0x"), 16), crate::cheatwatch::REGISTERS.iter().position(|r| r == reg)) {
            (Ok(off), Some(key)) => {
                crate::cheatwatch::watch_exec(&[base() + off], Some(key));
                return format!("trainer: watching image+{off:#x} by {reg}");
            }
            _ => return "trainer: watchexec <hex offset> <register>".to_owned(),
        },
        // Up to four instructions of the image watched as they run, each hit once with its stack (tests):
        // `trainer watchexecs 2eba930 cee0b0`.
        ["watchexecs", offs @ ..] if !offs.is_empty() => {
            let places: Vec<usize> = offs.iter().filter_map(|o| usize::from_str_radix(o.trim_start_matches("0x"), 16).ok()).take(4).map(|o| base() + o).collect();
            crate::cheatwatch::watch_exec(&places, None);
            return format!("trainer: watching {} instructions", places.len());
        }
        // An instruction watched with the 32 words a register points at (a record a call is given), tests:
        // `trainer watchdump 2eba97f r9`.
        ["watchdump", off, reg] => match (usize::from_str_radix(off.trim_start_matches("0x"), 16), crate::cheatwatch::REGISTERS.iter().position(|r| r == reg)) {
            (Ok(off), Some(r)) => {
                crate::cheatwatch::watch_dump(base() + off, r);
                return format!("trainer: watching image+{off:#x} with the words at {reg}");
            }
            _ => return "trainer: watchdump <hex offset> <register>".to_owned(),
        },
        ["bodyguards"] => act(Action::More(more::Ask::Bodyguards)),
        ["explodecars"] => act(Action::More(more::Ask::ExplodeCars)),
        ["explosion"] => act(Action::More(more::Ask::ExplosionAhead)),
        ["explosion", d] => match d.parse::<f32>() {
            Ok(d) if (1.0..=100.0).contains(&d) => {
                more::set_explosion_distance(d);
                act(Action::More(more::Ask::ExplosionAhead))
            }
            _ => return "trainer: explosion [metres 1-100]".to_owned(),
        },
        ["popheads"] => act(Action::More(more::Ask::PopHeads)),
        ["carmine"] => act(Action::More(more::Ask::CarMine)),
        ["unlockcars"] => act(Action::More(more::Ask::UnlockCars)),
        ["putoutfires"] => act(Action::More(more::Ask::PutOutFires)),
        ["calloffpolice"] => act(Action::More(more::Ask::CallOffPolice)),
        ["dryoff"] => act(Action::More(more::Ask::DryOff)),
        // The explosion kind `explosion` asks for (tests): `trainer explosiontype 13`.
        ["explosiontype", k] => match k.parse::<u32>() {
            Ok(k) => {
                more::set_explosion_kind(k);
                return format!("trainer: explosion kind {k}");
            }
            Err(_) => return "trainer: explosiontype <n>".to_owned(),
        },
        // Whether the game has scripts of these names (looking for developer leftovers): `trainer scriptexists debug main`.
        ["scriptexists", names @ ..] if !names.is_empty() => {
            more::probe_scripts(names);
            act(Action::More(more::Ask::ProbeScripts))
        }
        // More of an item held, through the game's inventory record (tests): `trainer addamount 7c407083 5000 [n]`.
        ["addamount", h, a, rest @ ..] => match (u32::from_str_radix(h.trim_start_matches("0x"), 16), a.parse::<i64>(), rest.first().map_or(Ok(0), |n| n.parse::<u8>())) {
            (Ok(hash), Ok(amount), Ok(n)) => act(Action::More(more::Ask::AddAmount { hash, amount, n })),
            _ => return "trainer: addamount <hex hash> <amount> [n]".to_owned(),
        },
        // A new item in a container (tests): `trainer createitem 7c407083 5000 f4f89353b126003f`.
        ["createitem", h, a, c, rest @ ..] => match (
            u32::from_str_radix(h.trim_start_matches("0x"), 16),
            a.parse::<i64>(),
            u64::from_str_radix(c.trim_start_matches("0x"), 16),
            rest.first().map_or(Ok(0), |s| u32::from_str_radix(s.trim_start_matches("0x"), 16)),
        ) {
            (Ok(hash), Ok(amount), Ok(container), Ok(slot)) => act(Action::More(more::Ask::CreateItem { hash, amount, container, slot })),
            _ => return "trainer: createitem <hex hash> <amount> <hex container id>".to_owned(),
        },
        ["addid", i, a, rest @ ..] => match (
            u64::from_str_radix(i.trim_start_matches("0x"), 16),
            a.parse::<i64>(),
            rest.first().map_or(Ok(0), |k| u32::from_str_radix(k.trim_start_matches("0x"), 16)),
        ) {
            (Ok(id), Ok(amount), Ok(key)) => act(Action::More(more::Ask::AddToId { id, amount, key })),
            _ => return "trainer: addid <hex item id> <amount>".to_owned(),
        },
        // Money in the pocket (tests): `trainer money 10000`.
        ["money", a] => match a.parse::<i64>() {
            Ok(amount) => act(Action::More(more::Ask::AddMoney(amount))),
            Err(_) => return "trainer: money <amount>".to_owned(),
        },
        // How much of an item containers may hold, and setting it (tests): `trainer caps 7c407083 [999999999]`.
        ["caps", h, rest @ ..] => match (u32::from_str_radix(h.trim_start_matches("0x"), 16), rest.first().map(|v| v.parse::<u64>()).transpose()) {
            (Ok(hash), Ok(set)) => act(Action::More(more::Ask::Capacity { hash, set })),
            _ => return "trainer: caps <hex hash> [value]".to_owned(),
        },
        ["invlisteners"] => act(Action::More(more::Ask::ListListeners)),
        ["invlist"] => act(Action::More(more::Ask::ListInventory)),
        // Any switch of F8 by its place in `more::Toggle::ALL` (tests): `trainer toggle 8 on`.
        ["toggle", i, how] => match i.parse::<usize>().ok().and_then(|i| more::Toggle::ALL.get(i).copied()) {
            Some(t) => more::set(t, *how == "on"),
            None => return "trainer: toggle <0..> on|off".to_owned(),
        },
        ["attackme"] => act(Action::More(more::Ask::EveryoneAttacksYou)),
        ["launch", "cars"] => act(Action::More(more::Ask::LaunchCars)),
        ["launch", "people"] => act(Action::More(more::Ask::LaunchPeople)),
        ["clear"] => act(Action::More(more::Ask::ClearArea)),
        ["hour", h] => match h.parse::<u32>() {
            Ok(h) if h < 24 => act(Action::More(more::Ask::Hour(h))),
            _ => return "trainer: hour 0..23".to_owned(),
        },
        ["weapon", n] | ["vehicle", n] => {
            let Ok(n) = n.parse::<usize>() else { return "trainer: weapon|vehicle <index>".to_owned() };
            let ask = if words[0] == "weapon" {
                more::weapons().get(n).map(|w| more::Ask::GiveWeapon(w.0))
            } else {
                more::vehicles().get(n).map(|v| more::Ask::SpawnVehicle(v.0))
            };
            match ask {
                Some(a) => act(Action::More(a)),
                None => return "trainer: no such index".to_owned(),
            }
        }
        ["items", h] => match u32::from_str_radix(h.trim_start_matches("0x"), 16) {
            Ok(h) => return format!("trainer: items {h:#x}: {}", more::dump_items(h)),
            Err(_) => return "trainer: items <hex hash>".to_owned(),
        },
        // What writes an item's amount (money is currency_cash, 7c407083): each such item's amount (+0x18)
        // under a data breakpoint, up to four; the log names each instruction that changes it.
        ["watchitemread", h] => match u32::from_str_radix(h.trim_start_matches("0x"), 16) {
            Ok(h) => return format!("trainer: watchitemread {h:#x}: {}", more::watch_items_on(h, crate::cheatwatch::On::Access)),
            Err(_) => return "trainer: watchitemread <hex hash>".to_owned(),
        },
        ["watchitem", h] => match u32::from_str_radix(h.trim_start_matches("0x"), 16) {
            Ok(h) => return format!("trainer: watchitem {h:#x}: {}", more::watch_items(h)),
            Err(_) => return "trainer: watchitem <hex hash>".to_owned(),
        },
        // Each such item's container object (item+0x30), 0x100 bytes as hex (tests: where a record's container id is).
        ["itemcontainers", h] => match u32::from_str_radix(h.trim_start_matches("0x"), 16) {
            Ok(h) => return format!("trainer: itemcontainers {h:#x}: {}", more::dump_item_containers(h)),
            Err(_) => return "trainer: itemcontainers <hex hash>".to_owned(),
        },
        ["additem", h, n] => match (u32::from_str_radix(h.trim_start_matches("0x"), 16), n.parse::<i32>()) {
            (Ok(h), Ok(n)) => act(Action::AddItem(h, n)),
            _ => return "trainer: additem <hex hash> <count>".to_owned(),
        },
        ["lists"] => {
            let v: Vec<String> = more::vehicles().iter().take(400).enumerate().map(|(i, v)| format!("{i}:{}", v.1)).collect();
            let w: Vec<String> = more::weapons().iter().enumerate().map(|(i, w)| format!("{i}:{}", w.1)).collect();
            return format!("trainer: {} vehicles [{}] {} weapons [{}]", more::vehicles().len(), v.join(", "), w.len(), w.join(", "));
        }
        ["gamecheat", n] => match n.parse::<usize>() {
            Ok(n) if n < 16 => act(Action::GameCheatEntry(n as u8)),
            _ => return "trainer: gamecheat 0..15".to_owned(),
        },
        ["wanted", n] => match n.parse::<u32>() {
            Ok(n) if n <= WANTED_MAX => act(Action::Wanted(n)),
            _ => return "trainer: wanted 0..6".to_owned(),
        },
        ["run", m] => match m.parse::<f32>() {
            Ok(m) if m.is_finite() => set_run_speed(m),
            _ => return "trainer: run 1.0..2.0".to_owned(),
        },
        [name, how] => match Switch::ALL.iter().find(|s| s.word() == *name) {
            Some(&s) => set(s, *how == "on"),
            None => return format!("trainer: no switch {name}"),
        },
        _ => return "trainer: heal | weapons | wanted <n> | run <x> | <switch> on|off".to_owned(),
    }
    let on: Vec<&str> = Switch::ALL.iter().filter(|s| is_on(**s)).map(|s| s.word()).collect();
    let seen = lock(&SEEN);
    format!("trainer: {} on [{}] run {:.2} wanted {:?} ({}) ammo ({})", status(), on.join(" "), run_speed(), wanted_seen(), seen.wanted, seen.ammo)
}

// --- Remembered switches --------------------------------------------------------------------------

/// The switches of `trainer.txt`: `<switch> on|off` and `run <speed>`, one a line, `#` comments.
pub fn parse_saved(text: &str) -> (Vec<(Switch, bool)>, Option<f32>) {
    let mut switches = Vec::new();
    let mut run = None;
    for line in text.lines() {
        let line = line.split('#').next().unwrap_or("").trim();
        let mut words = line.split_whitespace();
        match (words.next(), words.next()) {
            (Some("run"), Some(m)) => run = m.parse::<f32>().ok().filter(|m| m.is_finite()).map(|m| m.clamp(1.0, 2.0)),
            (Some(name), Some(how)) => {
                if let Some(&s) = Switch::ALL.iter().find(|s| s.word() == name) {
                    switches.push((s, how == "on"));
                }
            }
            _ => {}
        }
    }
    (switches, run)
}

fn save() {
    let Some(path) = FILE.get() else { return };
    let mut text = String::from("# The trainer's switches (F8), kept for the next start. Delete this file to start with all off.\n");
    for s in Switch::ALL {
        text.push_str(&format!("{} {}\n", s.word(), if is_on(s) { "on" } else { "off" }));
    }
    text.push_str(&format!("run {}\n", run_speed()));
    if let Some(dir) = path.parent() {
        let _ = std::fs::create_dir_all(dir);
    }
    if let Err(e) = std::fs::write(path, text) {
        tracing::warn!(path = %path.display(), %e, "trainer: switches not saved");
    }
}

// --- Start -------------------------------------------------------------------------------------------

/// Checks the game's functions and hooks its cheat-input handler; the switches saved in `dir`'s
/// `trainer.txt` are on again. Called once, with the image mapped and before the title runs.
pub fn install(dir: &Path) {
    if std::env::var_os("VICTORY_TRAINER").is_some_and(|v| v == "0") {
        tracing::warn!("trainer: off (VICTORY_TRAINER=0), the game's code is left as it is");
        return;
    }
    let base = base();
    if base == 0 || BROKEN.get().is_some() {
        return;
    }
    let all = [
        CHEAT_PROCESS_PAD_INPUT, FIND_PLAYER_PED, PED_FROM_ID, PED_SET_DAMAGE_MULTIPLIER, PED_COMPONENT_32, PED_DEATH_STATE,
        PED_REVIVE_DOWNED, PED_SET_DOWNED, PED_SET_HEALTH, PED_GET_MAX_HEALTH, INV_SET_INFINITE_CLIP, INV_SET_INFINITE_AMMO,
        PED_COMPONENT_15, INVENTORY_GET, PED_SET_CONFIG_FLAG, PED_INFINITE_STAMINA, PED_COMPONENT_51, WANTED_COMPONENT,
        WANTED_CLEAR_FOR_PLAYER, WANTED_SET_LEVEL, WANTED_SET_MAX_LEVEL, WANTED_LEVEL_READ, WANTED_IGNORE_READ,
        ENTITY_TO_SCRIPT_HANDLE, PED_SET_WEAPONS_ENABLED, GAME_CHEAT_HEALTH, WANTED_UP, WANTED_DOWN, WEATHER_NEXT,
        CHEAT_SPAWN_VEHICLE, VEHICLE_REQUEST_FIX, PLAYER_VEHICLE_READ,
    ];
    let mut broken: Vec<&'static str> = all.iter().chain(more::SITES).filter(|s| !site_matches(base, s)).map(|s| s.name).collect();
    broken.extend(more::slot_broken(base));
    broken.extend(more::natives_broken(base));
    let all = all.len() + more::SITES.len();
    if broken.is_empty() {
        tracing::warn!(functions = all, "trainer: every game function it uses is where VIper's map says");
    } else {
        tracing::warn!(?broken, "trainer: these game functions differ from 1.0.2.1; the cheats that use them are off");
    }
    let hook_ok = !broken.contains(&CHEAT_PROCESS_PAD_INPUT.name);
    let _ = BROKEN.set(broken);
    let path = dir.join("trainer.txt");
    if let Ok(text) = std::fs::read_to_string(&path) {
        let (switches, run) = parse_saved(&text);
        for (s, on) in switches {
            WANT[s.index()].store(on, Ordering::Relaxed);
        }
        if let Some(m) = run {
            RUN.store(m.to_bits(), Ordering::Relaxed);
        }
        let on: Vec<&str> = Switch::ALL.iter().filter(|s| is_on(**s)).map(|s| s.word()).collect();
        tracing::warn!(path = %path.display(), ?on, run = run_speed(), "trainer: switches from the last time");
    }
    let _ = FILE.set(path);
    more::load_places(dir);
    more::keep_cash_unlimited();
    if site_matches(base, &CASH_CAPACITY) {
        // SAFETY: the 9 bytes were just compared (two whole instructions, position independent).
        match unsafe { no_cash_limit(base + CASH_CAPACITY.rva as usize) } {
            Ok(()) => tracing::warn!("trainer: cash has no limit in pockets and stashes (image+{:#x})", CASH_CAPACITY.rva),
            Err(e) => tracing::warn!(e, "trainer: could not lift the cash limit"),
        }
    }
    if !hook_ok {
        return;
    }
    // SAFETY: the 7 bytes were just compared with VIper's (`push rsi; push rdi; push rbx; sub rsp, 0x30`,
    // position independent); a title already running is stopped while they are replaced (`detour`).
    match unsafe { detour(base + CHEAT_PROCESS_PAD_INPUT.rva as usize, 7, on_game_thread) } {
        Ok(stub) => {
            HOOKED.store(true, Ordering::Relaxed);
            tracing::warn!(stub = format_args!("{stub:#x}"), "trainer: hooked the game's cheat-input handler (image+{:#x})", CHEAT_PROCESS_PAD_INPUT.rva);
        }
        Err(e) => tracing::warn!(e, "trainer: could not hook the cheat-input handler; the trainer is off"),
    }
}

// --- The hook ------------------------------------------------------------------------------------------

/// Machine code of the stub: saves the volatile registers, calls `hook`, restores them, runs the
/// `original` bytes and jumps to `back`. Entered with `rsp` = 8 mod 16 (a function's entry); the
/// seven pushes leave it at 0 mod 16 for the call.
fn stub_code(hook: usize, original: &[u8], back: usize) -> Vec<u8> {
    let mut c = vec![
        0x51, // push rcx
        0x52, // push rdx
        0x41, 0x50, // push r8
        0x41, 0x51, // push r9
        0x41, 0x52, // push r10
        0x41, 0x53, // push r11
        0x50, // push rax
        0x48, 0x83, 0xEC, 0x20, // sub rsp, 0x20 (the callee's home space)
        0x48, 0xB8, // mov rax, imm64
    ];
    c.extend_from_slice(&(hook as u64).to_le_bytes());
    c.extend_from_slice(&[
        0xFF, 0xD0, // call rax
        0x48, 0x83, 0xC4, 0x20, // add rsp, 0x20
        0x58, // pop rax
        0x41, 0x5B, // pop r11
        0x41, 0x5A, // pop r10
        0x41, 0x59, // pop r9
        0x41, 0x58, // pop r8
        0x5A, // pop rdx
        0x59, // pop rcx
    ]);
    c.extend_from_slice(original);
    c.extend_from_slice(&[0xFF, 0x25, 0, 0, 0, 0]); // jmp [rip+0]
    c.extend_from_slice(&(back as u64).to_le_bytes());
    c
}

/// Executable memory within a 32-bit jump of `near`.
fn alloc_near(near: usize, size: usize) -> Option<usize> {
    use windows_sys::Win32::System::Memory::{MEM_COMMIT, MEM_RELEASE, MEM_RESERVE, PAGE_EXECUTE_READWRITE, VirtualAlloc, VirtualFree};
    const STEP: usize = 0x1_0000;
    for i in 1..0x6000usize {
        for at in [near.checked_sub(i * STEP), near.checked_add(i * STEP)].into_iter().flatten() {
            let at = at & !(STEP - 1);
            // SAFETY: asks for fresh pages at a hint; fails if the range is taken.
            let p = unsafe { VirtualAlloc(at as *const _, size, MEM_RESERVE | MEM_COMMIT, PAGE_EXECUTE_READWRITE) } as usize;
            if p == 0 {
                continue;
            }
            if p.abs_diff(near) < 0x7000_0000 {
                return Some(p);
            }
            // SAFETY: just allocated, not used.
            unsafe { VirtualFree(p as *mut _, 0, MEM_RELEASE) };
        }
    }
    None
}

/// Cash's capacity (definition hash 0x7C407083 in rbx) raised to 999,999,999 where the game found a smaller one
/// (0 stays 0: cash not allowed there; above stays, -1 is "no limit"), then the 9 bytes replaced, then back.
///
/// # Safety
/// `site` must be [`CASH_CAPACITY`]'s place, its bytes checked.
unsafe fn no_cash_limit(site: usize) -> Result<(), &'static str> {
    let stub = alloc_near(site, 4096).ok_or("no memory within a jump of the function")?;
    let mut c = vec![
        0x48, 0x89, 0xF8, // mov rax, rdi
        0x81, 0xFB, 0x83, 0x70, 0x40, 0x7C, // cmp ebx, 0x7C407083
        0x75, 0x12, // jne back
        0x48, 0x85, 0xC0, // test rax, rax
        0x74, 0x0D, // je back
        0x48, 0x3D, 0xFF, 0xC9, 0x9A, 0x3B, // cmp rax, 999999999
        0x73, 0x05, // jae back
        0xB8, 0xFF, 0xC9, 0x9A, 0x3B, // mov eax, 999999999
        0xC5, 0xF8, 0x28, 0x74, 0x24, 0x50, // back: vmovaps xmm6, [rsp+0x50]
        0xE9, // jmp site + 9
    ];
    let rel = ((site + 9) as i64 - (stub + c.len() + 4) as i64) as i32;
    c.extend_from_slice(&rel.to_le_bytes());
    // SAFETY: fresh executable pages of 4096 bytes, more than the stub.
    unsafe { std::ptr::copy_nonoverlapping(c.as_ptr(), stub as *mut u8, c.len()) };
    // SAFETY: the caller's.
    unsafe { jump_to(site, 9, stub, c.len()) }
}

/// Writes a jump to `stub` over the `len` bytes at `site` (nops after it), every other thread stopped.
///
/// # Safety
/// `site..site + len` must be whole instructions that `stub` runs in their place.
unsafe fn jump_to(site: usize, len: usize, stub: usize, stub_len: usize) -> Result<(), &'static str> {
    use windows_sys::Win32::System::Diagnostics::Debug::FlushInstructionCache;
    use windows_sys::Win32::System::Memory::{PAGE_EXECUTE_READWRITE, VirtualProtect};
    use windows_sys::Win32::System::Threading::GetCurrentProcess;
    let rel = (stub as i64 - (site as i64 + 5)) as i32;
    let mut jump = vec![0xE9];
    jump.extend_from_slice(&rel.to_le_bytes());
    jump.resize(len, 0x90);
    let mut old = 0;
    // SAFETY: the function's own page, made writable for the jump and set back.
    unsafe {
        if VirtualProtect(site as *const _, len, PAGE_EXECUTE_READWRITE, &mut old) == 0 {
            return Err("the function's page cannot be made writable");
        }
    }
    let written = threads_stopped(site, len, || {
        // SAFETY: the page is writable; no thread runs these bytes now.
        unsafe { std::ptr::copy_nonoverlapping(jump.as_ptr(), site as *mut u8, len) };
    });
    // SAFETY: as above.
    unsafe {
        VirtualProtect(site as *const _, len, old, &mut old);
        FlushInstructionCache(GetCurrentProcess(), site as *const _, len);
        FlushInstructionCache(GetCurrentProcess(), stub as *const _, stub_len);
    }
    if written { Ok(()) } else { Err("a game thread kept running the bytes") }
}

/// Replaces the first `len` (5 or more, position independent) bytes at `site` with a jump to a stub that
/// calls `hook` and then runs them. Returns the stub's address.
///
/// # Safety
/// `site` must be the start of a function whose first `len` bytes are whole, position-independent
/// instructions, and no thread may be running them while they are replaced.
unsafe fn detour(site: usize, len: usize, hook: extern "C" fn()) -> Result<usize, &'static str> {
    use windows_sys::Win32::System::Diagnostics::Debug::FlushInstructionCache;
    use windows_sys::Win32::System::Memory::{PAGE_EXECUTE_READWRITE, VirtualProtect};
    use windows_sys::Win32::System::Threading::GetCurrentProcess;
    if len < 5 {
        return Err("fewer than 5 bytes");
    }
    let mut original = vec![0u8; len];
    if !cheats::read(site, &mut original) {
        return Err("the function cannot be read");
    }
    let code = stub_code(hook as usize, &original, site + len);
    let stub = alloc_near(site, 4096).ok_or("no memory within a jump of the function")?;
    // SAFETY: fresh executable pages of 4096 bytes, more than the stub.
    unsafe { std::ptr::copy_nonoverlapping(code.as_ptr(), stub as *mut u8, code.len()) };
    let rel = (stub as i64 - (site as i64 + 5)) as i32;
    let mut jump = vec![0xE9];
    jump.extend_from_slice(&rel.to_le_bytes());
    jump.resize(len, 0x90);
    let mut old = 0;
    // SAFETY: the function's own page, made writable for the jump and set back.
    unsafe {
        if VirtualProtect(site as *const _, len, PAGE_EXECUTE_READWRITE, &mut old) == 0 {
            return Err("the function's page cannot be made writable");
        }
    }
    // The title may already run (the DLL put in a running game): every other thread is stopped while the
    // jump is written, and none of them may stand in the bytes replaced.
    let written = threads_stopped(site, len, || {
        // SAFETY: the page is writable; no thread runs these bytes now.
        unsafe { std::ptr::copy_nonoverlapping(jump.as_ptr(), site as *mut u8, len) };
    });
    // SAFETY: as above.
    unsafe {
        VirtualProtect(site as *const _, len, old, &mut old);
        FlushInstructionCache(GetCurrentProcess(), site as *const _, len);
        FlushInstructionCache(GetCurrentProcess(), stub as *const _, code.len());
    }
    if !written {
        return Err("a game thread kept running the function's first bytes");
    }
    Ok(stub)
}

/// Runs `f` with every other thread of the process stopped, at a moment when none of them is at an instruction
/// in `site..site + len`; false when that moment did not come (it is tried 200 times). Nothing is allocated
/// while the threads are stopped: one of them may hold the heap's lock.
fn threads_stopped(site: usize, len: usize, f: impl FnOnce()) -> bool {
    use windows_sys::Win32::Foundation::{CloseHandle, HANDLE, INVALID_HANDLE_VALUE};
    use windows_sys::Win32::System::Diagnostics::Debug::{CONTEXT, CONTEXT_CONTROL_AMD64, GetThreadContext};
    use windows_sys::Win32::System::Diagnostics::ToolHelp::{CreateToolhelp32Snapshot, TH32CS_SNAPTHREAD, THREADENTRY32, Thread32First, Thread32Next};
    use windows_sys::Win32::System::Threading::{GetCurrentThreadId, OpenThread, ResumeThread, SuspendThread, THREAD_GET_CONTEXT, THREAD_SUSPEND_RESUME};
    // SAFETY: a plain query.
    let me = unsafe { GetCurrentThreadId() };
    let mut f = Some(f);
    for _ in 0..200 {
        // The threads, listed and opened before any is stopped.
        let mut handles: Vec<HANDLE> = Vec::with_capacity(512);
        // SAFETY: a snapshot of the system's threads, walked with a sized entry and closed; ours are opened.
        unsafe {
            let snap = CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD, 0);
            if snap == INVALID_HANDLE_VALUE {
                return false;
            }
            let mut e: THREADENTRY32 = std::mem::zeroed();
            e.dwSize = std::mem::size_of::<THREADENTRY32>() as u32;
            let mut more = Thread32First(snap, &mut e) != 0;
            while more {
                if e.th32OwnerProcessID == std::process::id() && e.th32ThreadID != me {
                    let h = OpenThread(THREAD_SUSPEND_RESUME | THREAD_GET_CONTEXT, 0, e.th32ThreadID);
                    if !h.is_null() {
                        handles.push(h);
                    }
                }
                more = Thread32Next(snap, &mut e) != 0;
            }
            CloseHandle(snap);
        }
        let mut stopped: Vec<bool> = vec![false; handles.len()];
        let mut clear = true;
        // SAFETY: threads of our own process, stopped and let go again; contexts on the stack.
        unsafe {
            for (i, &h) in handles.iter().enumerate() {
                if SuspendThread(h) != u32::MAX {
                    stopped[i] = true;
                    let mut c: CONTEXT = std::mem::zeroed();
                    c.ContextFlags = CONTEXT_CONTROL_AMD64;
                    if GetThreadContext(h, &mut c) != 0 && (site..site + len).contains(&(c.Rip as usize)) {
                        clear = false;
                    }
                }
            }
            if clear && let Some(f) = f.take() {
                f();
            }
            for (&h, _) in handles.iter().zip(&stopped).filter(|(_, s)| **s) {
                ResumeThread(h);
            }
            for &h in &handles {
                CloseHandle(h);
            }
        }
        if clear {
            return true;
        }
        std::thread::sleep(std::time::Duration::from_millis(2));
    }
    false
}

/// Called by the game's cheat-input job (any of its worker threads): one at a time, the rest pass.
extern "C" fn on_game_thread() {
    CALLS.fetch_add(1, Ordering::Relaxed);
    let now = now_ms();
    LAST_CALL_MS.store(now, Ordering::Relaxed);
    static WORK: Mutex<Work> = Mutex::new(Work::new());
    let _ = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
        if let Ok(mut w) = WORK.try_lock() {
            w.service(now);
        }
    }));
}

/// What the hook keeps between calls.
struct Work {
    /// The player ped and its pool slot when the switches were last applied.
    ped: (usize, u32),
    checked: u64,
    /// Invincibility's ped, slot and that ped's own multipliers (put back when switched off).
    saved: Option<(usize, u32, [f32; DAMAGE_TYPES])>,
    /// Which switches were put on (to put them off once).
    applied: [bool; 4],
    run_applied: bool,
    topped_up: u32,
}

macro_rules! game {
    ($site:expr, fn($($a:ty),*) $(-> $r:ty)?) => {{
        // SAFETY (the caller's): the site's bytes were checked at install.
        unsafe { std::mem::transmute::<usize, extern "C" fn($($a),*) $(-> $r)?>(base() + $site.rva as usize) }
    }};
}

fn rd_u64(at: usize) -> Option<u64> {
    let mut b = [0u8; 8];
    cheats::read(at, &mut b).then(|| u64::from_le_bytes(b))
}

fn rd_u32(at: usize) -> Option<u32> {
    let mut b = [0u8; 4];
    cheats::read(at, &mut b).then(|| u32::from_le_bytes(b))
}

fn rd_f32(at: usize) -> Option<f32> {
    rd_u32(at).map(f32::from_bits)
}

/// The pool slot (index and generation) of a live ped, `None` if `ped` is not one.
fn ped_slot(ped: usize) -> Option<u32> {
    if ped == 0 {
        return None;
    }
    let pool = rd_u64(base() + PED_POOL as usize)? as usize;
    let storage = rd_u64(pool + POOL_STORAGE)? as usize;
    let stride = rd_u32(pool + POOL_STRIDE)? as usize;
    let cap = rd_u32(pool + POOL_CAPACITY)? as usize;
    if pool == 0 || storage == 0 || stride == 0 || ped < storage || !(ped - storage).is_multiple_of(stride) {
        return None;
    }
    let idx = (ped - storage) / stride;
    if idx >= cap {
        return None;
    }
    let flags = rd_u64(pool + POOL_FLAGS)? as usize;
    let f = rd_u32(flags + 4 * idx)?;
    let mask = rd_u32(pool + POOL_LIVE_MASK)?;
    ((mask & !f) == 0).then_some(idx as u32 | (f & POOL_GENERATION))
}

fn entity_id(ped: usize) -> u32 {
    rd_u32(ped + ENTITY_ID).unwrap_or(0x1_FFFF)
}

fn damage(ped: usize) -> Option<[f32; DAMAGE_TYPES]> {
    let comp = game!(PED_COMPONENT_32, fn(u32) -> usize)(entity_id(ped));
    let block = rd_u64(comp.checked_add(DAMAGE_BLOCK)?)? as usize;
    if comp == 0 || block == 0 {
        return None;
    }
    let mut out = [1.0; DAMAGE_TYPES];
    for (t, v) in out.iter_mut().enumerate() {
        *v = rd_f32(block + DAMAGE_FIRST + DAMAGE_STRIDE * t)?;
    }
    Some(out)
}

fn set_damage(ped: usize, values: &[f32; DAMAGE_TYPES]) {
    let set = game!(PED_SET_DAMAGE_MULTIPLIER, fn(usize, i32, f32));
    for (t, &v) in values.iter().enumerate() {
        set(ped, t as i32, v);
    }
}

fn wanted_component(ped: usize) -> usize {
    game!(WANTED_COMPONENT, fn(u32) -> usize)(entity_id(ped))
}

/// Gets the player up when downed and fills the health; false when dying or dead.
fn heal(ped: usize) -> bool {
    match game!(PED_DEATH_STATE, fn(u32) -> u8)(entity_id(ped)) {
        s if s >= DYING => return false,
        DOWNED => {
            game!(PED_REVIVE_DOWNED, fn(usize))(ped);
            game!(PED_SET_DOWNED, fn(usize, u32))(ped, 0);
        }
        _ => {}
    }
    let max = game!(PED_GET_MAX_HEALTH, fn(usize) -> f32)(ped);
    game!(PED_SET_HEALTH, fn(usize, f32, u8))(ped, max, 1);
    true
}

/// The player's health, through the path found with the F8 search (cheats.txt, 30/11/2026).
fn player_health() -> Option<f32> {
    let block = rd_u64(base() + 0x7c1_7ba0)? as usize;
    let at = rd_u64(block.checked_add(0x120)?)? as usize;
    if at == 0 {
        return None;
    }
    rd_f32(at + 0x130)
}

const NO_DAMAGE: [f32; DAMAGE_TYPES] = [0.0; DAMAGE_TYPES];

impl Work {
    const fn new() -> Work {
        Work { ped: (0, 0), checked: 0, saved: None, applied: [false; 4], run_applied: false, topped_up: 0 }
    }

    fn service(&mut self, now: u64) {
        let ped = rd_u64(base() + LOCAL_PLAYER_PED as usize).unwrap_or(0) as usize;
        let slot = ped_slot(ped);
        HAS_PLAYER.store(slot.is_some(), Ordering::Relaxed);
        let Some(slot) = slot else { return };
        let actions = std::mem::take(&mut *lock(&ACTIONS));
        for a in actions {
            self.run(a, ped);
        }
        more::service(ped, now);
        let new_ped = (ped, slot) != self.ped;
        if !new_ped && !DIRTY.swap(false, Ordering::Relaxed) && now.saturating_sub(self.checked) < KEEP_MS {
            return;
        }
        if new_ped && self.ped.0 != 0 {
            tracing::warn!(ped = format_args!("{ped:#x}"), "trainer: a new player ped (a death or another character): the switches again");
        }
        self.ped = (ped, slot);
        self.checked = now;
        if works(Switch::NeverWanted.needs()) {
            let w = wanted_component(ped);
            if w != 0 {
                WANTED_SEEN.store(rd_u32(w + WANTED_CURRENT_LEVEL).unwrap_or(0).min(WANTED_MAX), Ordering::Relaxed);
                let ignored = rd_u32(w + WANTED_FLAGS).is_some_and(|f| f & WANTED_IGNORE_CRIMES != 0);
                let max = rd_u32(base() + WANTED_MAX_LEVEL_GLOBAL as usize).unwrap_or(u32::MAX);
                SEEN.lock().unwrap_or_else(|e| e.into_inner()).wanted = format!("max {max} crimes {}", if ignored { "ignored" } else { "counted" });
            }
        }
        for s in Switch::ALL {
            if available(s) {
                self.keep(s, ped, slot);
            }
        }
        if run_available() {
            let m = run_speed();
            if m != 1.0 || self.run_applied {
                let comp = game!(PED_COMPONENT_51, fn(u32) -> usize)(entity_id(ped));
                if comp != 0 {
                    cheats::write(comp + PLAYER_RUN_MULTIPLIER, &m.to_le_bytes());
                    self.run_applied = m != 1.0;
                }
            }
        }
    }

    /// Holds one switch on `ped` (on or off).
    fn keep(&mut self, s: Switch, ped: usize, slot: u32) {
        let on = is_on(s);
        let i = s.index();
        if !on && !self.applied[i] {
            return;
        }
        match s {
            Switch::Invincible => {
                if on {
                    let now = damage(ped);
                    if now != Some(NO_DAMAGE) {
                        if self.saved.is_none_or(|(p, sl, _)| (p, sl) != (ped, slot)) {
                            let own = now.unwrap_or([1.0; DAMAGE_TYPES]);
                            self.saved = Some((ped, slot, if own == NO_DAMAGE { [1.0; DAMAGE_TYPES] } else { own }));
                        }
                        set_damage(ped, &NO_DAMAGE);
                        if !self.applied[i] {
                            note("invincible on".to_owned());
                        }
                    }
                    // Hits that skip the multipliers (falls, scripted damage): get up, fill the health.
                    if works(Action::Heal.needs()) {
                        let downed = game!(PED_DEATH_STATE, fn(u32) -> u8)(entity_id(ped)) == DOWNED;
                        // The game's own maximum (170 at the start), not the field beside the health.
                        let max = game!(PED_GET_MAX_HEALTH, fn(usize) -> f32)(ped);
                        let low = player_health().is_some_and(|h| max > 0.0 && h < max - 0.5);
                        if (downed || low) && heal(ped) {
                            self.topped_up += 1;
                            if self.topped_up <= 5 {
                                tracing::warn!(downed, "trainer: invincible: health filled again");
                            }
                        }
                    }
                } else {
                    match self.saved.take() {
                        Some((p, sl, own)) if (p, sl) == (ped, slot) => set_damage(ped, &own),
                        _ if damage(ped) == Some(NO_DAMAGE) => set_damage(ped, &[1.0; DAMAGE_TYPES]),
                        _ => {}
                    }
                    note("invincible off".to_owned());
                }
            }
            Switch::InfiniteAmmo => {
                let inv = game!(INVENTORY_GET, fn(u32) -> usize)(entity_id(ped));
                if inv == 0 {
                    return;
                }
                game!(INV_SET_INFINITE_CLIP, fn(usize, u8))(inv + INVENTORY_QUERY, on as u8);
                game!(INV_SET_INFINITE_AMMO, fn(usize, u8))(inv + INVENTORY_QUERY, on as u8);
                // The two bytes the setters write (clip: bit 0 of +0x2BE; reserve: +0x2BD), for the log.
                let mut b = [0u8; 2];
                if cheats::read(inv + INVENTORY_QUERY + 0x2BD, &mut b) {
                    SEEN.lock().unwrap_or_else(|e| e.into_inner()).ammo = format!("inventory {inv:#x} bytes {:02x} {:02x}", b[0], b[1]);
                }
                let comp = game!(PED_COMPONENT_15, fn(usize) -> usize)(ped);
                if comp != 0
                    && let Some(f) = rd_u32(comp + COMP15_FLAGS)
                {
                    let f = if on { f | COMP15_INFINITE_CLIP } else { f & !COMP15_INFINITE_CLIP };
                    cheats::write(comp + COMP15_FLAGS, &f.to_le_bytes());
                }
                if on != self.applied[i] {
                    note(format!("infinite ammo {}", if on { "on" } else { "off" }));
                }
            }
            Switch::InfiniteStamina => {
                let has = game!(PED_INFINITE_STAMINA, fn(usize) -> bool)(ped);
                if has != on {
                    game!(PED_SET_CONFIG_FLAG, fn(usize, u32, u8))(ped, CONFIG_FLAG_INFINITE_STAMINA, on as u8);
                    note(format!("infinite stamina {}", if on { "on" } else { "off" }));
                }
            }
            Switch::NeverWanted => {
                let w = wanted_component(ped);
                let max_at = base() + WANTED_MAX_LEVEL_GLOBAL as usize;
                if on {
                    if rd_u32(max_at).is_some_and(|m| m != 0) {
                        game!(WANTED_SET_MAX_LEVEL, fn(i32))(0);
                    }
                    if w != 0 {
                        if rd_u32(w + WANTED_CURRENT_LEVEL).is_some_and(|l| l > 0) {
                            game!(WANTED_CLEAR_FOR_PLAYER, fn(usize))(ped);
                        }
                        if let Some(f) = rd_u32(w + WANTED_FLAGS).filter(|f| f & WANTED_IGNORE_CRIMES == 0) {
                            cheats::write(w + WANTED_FLAGS, &(f | WANTED_IGNORE_CRIMES).to_le_bytes());
                        }
                    }
                    if !self.applied[i] {
                        note("never wanted on".to_owned());
                    }
                } else {
                    game!(WANTED_SET_MAX_LEVEL, fn(i32))(WANTED_MAX as i32);
                    if w != 0
                        && let Some(f) = rd_u32(w + WANTED_FLAGS)
                    {
                        cheats::write(w + WANTED_FLAGS, &(f & !WANTED_IGNORE_CRIMES).to_le_bytes());
                    }
                    note("never wanted off".to_owned());
                }
            }
        }
        self.applied[i] = on;
    }

    fn run(&mut self, a: Action, ped: usize) {
        if !works(a.needs()) {
            note("that is not in this game version".to_owned());
            return;
        }
        match a {
            Action::Heal => note(if heal(ped) { "healed".to_owned() } else { "too late: dying".to_owned() }),
            Action::Wanted(0) => {
                game!(WANTED_CLEAR_FOR_PLAYER, fn(usize))(ped);
                note("wanted level cleared".to_owned());
            }
            Action::Wanted(n) => {
                if is_on(Switch::NeverWanted) {
                    note("never wanted is on: switch it off first".to_owned());
                    return;
                }
                game!(WANTED_SET_LEVEL, fn(usize, i32, u8, u8, u8))(ped, n.min(WANTED_MAX) as i32, 1, 1, 1);
                // It takes effect in the same call; where the game's scripts keep the police away (the
                // player's neighbourhood) it stays where it was.
                let w = wanted_component(ped);
                let now = if w == 0 { None } else { rd_u32(w + WANTED_CURRENT_LEVEL) };
                note(match now {
                    Some(l) if l == n => format!("wanted level {n}"),
                    Some(l) => format!("the game kept the wanted level at {l} here"),
                    None => format!("wanted level {n} asked"),
                });
            }
            Action::AllowWeapons => {
                let mut h = [0u64; 2];
                game!(ENTITY_TO_SCRIPT_HANDLE, fn(usize, *mut [u64; 2], i32))(ped, &mut h, 2);
                if h[0] == 0 {
                    note("no script handle for the player".to_owned());
                    return;
                }
                game!(PED_SET_WEAPONS_ENABLED, fn(*const [u64; 2], u64))(&h, 1);
                note("weapons allowed here (a script may put them away again)".to_owned());
            }
            Action::GameHealth => {
                game!(GAME_CHEAT_HEALTH, fn())();
                note("the game's health cheat: health, armour, vehicle repaired".to_owned());
            }
            Action::WantedStep(up) => {
                if up && is_on(Switch::NeverWanted) {
                    note("never wanted is on: switch it off first".to_owned());
                    return;
                }
                let w = wanted_component(ped);
                let before = if w == 0 { None } else { rd_u32(w + WANTED_CURRENT_LEVEL) };
                if up {
                    game!(WANTED_UP, fn(usize))(ped);
                } else {
                    game!(WANTED_DOWN, fn(usize))(ped);
                }
                let after = if w == 0 { None } else { rd_u32(w + WANTED_CURRENT_LEVEL) };
                note(match (before, after) {
                    (Some(b), Some(a)) if a != b => format!("wanted level {a}"),
                    (Some(b), Some(_)) => format!("the game kept the wanted level at {b} here"),
                    _ => format!("a wanted star {}", if up { "up" } else { "down" }),
                });
            }
            Action::NextWeather => {
                game!(WEATHER_NEXT, fn())();
                note("the next weather".to_owned());
            }
            Action::SpawnCar(i) => {
                let Some(&model) = CHEAT_CARS.get(usize::from(i)) else { return };
                game!(CHEAT_SPAWN_VEHICLE, fn(u64))(model);
                note(format!("car {} asked for: it appears beside the player in a moment", i + 1));
            }
            Action::More(a) => more::run(a, ped, now_ms()),
            Action::AddItem(h, n) => more::add_item_now(ped, h, n),
            Action::GameCheatEntry(n) => {
                // The table holds the effects' addresses as the image was placed (relocated): one inside
                // the image's code is called; anything else is not.
                let (base, size) = cheats::image();
                let f = rd_u64(base + CHEAT_TABLE as usize + 8 * usize::from(n)).unwrap_or(0) as usize;
                if f <= base || f >= base + size {
                    note(format!("game cheat {n}: no function there"));
                    return;
                }
                tracing::warn!(n, at = format_args!("image+{:#x}", f - base), "trainer: the game's cheat effect");
                // SAFETY: an entry of the game's own table, called as its handler calls it (no arguments).
                let call: extern "C" fn() = unsafe { std::mem::transmute(f) };
                call();
                note(format!("game cheat {n} run (image+{:X})", f - base));
            }
            Action::RepairCar => {
                let veh = rd_u64(base() + PLAYER_VEHICLE as usize).unwrap_or(0) as usize;
                if veh == 0 {
                    note("no vehicle to repair: get in one first".to_owned());
                    return;
                }
                game!(VEHICLE_REQUEST_FIX, fn(usize))(veh);
                note("vehicle repaired (shown on the next frame)".to_owned());
            }
        }
    }
}

pub mod more;

#[cfg(test)]
mod tests {
    use super::*;
    use std::sync::atomic::AtomicU32;

    #[test]
    fn the_saved_switches_are_read_back() {
        let (s, run) = parse_saved("# x\ninvincible on\ninfinite_ammo off\nnever_wanted on # yes\nrun 1.5\nnonsense on\n");
        assert_eq!(s, vec![(Switch::Invincible, true), (Switch::InfiniteAmmo, false), (Switch::NeverWanted, true)]);
        assert_eq!(run, Some(1.5));
        assert_eq!(parse_saved("run 9").1, Some(2.0));
    }

    static HOOK_RAN: AtomicU32 = AtomicU32::new(0);
    extern "C" fn count() {
        HOOK_RAN.fetch_add(1, Ordering::SeqCst);
    }

    #[test]
    fn a_detoured_function_runs_the_hook_then_itself() {
        use windows_sys::Win32::System::Memory::{MEM_COMMIT, MEM_RESERVE, PAGE_EXECUTE_READWRITE, VirtualAlloc};
        // The game's prologue, then `add rsp, 0x30; pop rbx; pop rdi; pop rsi; mov eax, ecx; add eax, 1; ret`.
        let body: [u8; 19] = [
            0x56, 0x57, 0x53, 0x48, 0x83, 0xEC, 0x30, 0x48, 0x83, 0xC4, 0x30, 0x5B, 0x5F, 0x5E, 0x89, 0xC8, 0x83, 0xC0, 0x01,
        ];
        // SAFETY: fresh executable memory, filled before it runs.
        let f = unsafe { VirtualAlloc(std::ptr::null(), 4096, MEM_RESERVE | MEM_COMMIT, PAGE_EXECUTE_READWRITE) } as usize;
        assert_ne!(f, 0);
        unsafe {
            std::ptr::copy_nonoverlapping(body.as_ptr(), f as *mut u8, body.len());
            *((f + body.len()) as *mut u8) = 0xC3;
        }
        let call: extern "C" fn(u32) -> u32 = unsafe { std::mem::transmute(f) };
        assert_eq!(call(41), 42);
        // SAFETY: our own function above, nothing runs it now.
        unsafe { detour(f, 7, count) }.expect("detour");
        assert_eq!(call(41), 42, "the first argument survives the hook");
        assert_eq!(call(1), 2);
        assert_eq!(HOOK_RAN.load(Ordering::SeqCst), 2);
    }

    #[test]
    fn run_speeds_go_round() {
        RUN.store(1.0f32.to_bits(), Ordering::Relaxed);
        assert_eq!(next_run_speed(1), 1.25);
        assert_eq!(next_run_speed(-1), 2.0);
    }
}
