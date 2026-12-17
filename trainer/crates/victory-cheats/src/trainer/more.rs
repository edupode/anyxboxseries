//! More of the trainer (0.3.54): any vehicle and any weapon by name, teleports (the map's waypoint,
//! ahead, saved places), noclip, the vehicle you drive (flip, boost, no damage), the clock, the weather,
//! slow motion and clearing the area.
//!
//! The map is VIper's again (the Whiplash contribution, `viper-layout/src/game.rs` and
//! `viper-rt/src/engine.rs`, LGPL, the game's executable, version 1.0.2.1): only addresses and offsets are
//! taken, every function is compared with the bytes VIper expects at [`super::install`], and a cheat whose
//! functions moved is off. Everything here runs on the game's thread, in the trainer's hook.

use std::path::PathBuf;
use std::sync::atomic::{AtomicBool, AtomicU32, Ordering};
use std::sync::{Mutex, MutexGuard, OnceLock};

use super::{Site, base, cheats, entity_id, lock, note, rd_f32, rd_u32, rd_u64, works};

#[path = "adults.rs"]
mod adults;
#[path = "naked.rs"]
mod naked;
#[path = "flight.rs"]
mod flight;

// --- The game's functions (VIper's map; the bytes each starts with in 1.0.2.1) -------------------------

const GET_ARCHETYPE_FROM_HASH: Site = Site { name: "GET_ARCHETYPE_FROM_HASH", rva: 0x000B_F810, bytes: &[0x56, 0x57, 0x55, 0x53, 0x48, 0x85, 0xc9, 0x74, 0x4b, 0x44, 0x8b, 0x15, 0xb4, 0x64, 0x61, 0x07] };
/// `bool HasModelLoaded(u32 modelId)` (VIper's map).
const HAS_MODEL_LOADED: Site = Site { name: "HAS_MODEL_LOADED", rva: 0x04F1_6110, bytes: &[0x41, 0x57, 0x41, 0x56, 0x41, 0x55, 0x41, 0x54, 0x56, 0x57, 0x55, 0x53, 0x48, 0x83, 0xec, 0x28, 0x89, 0xcd, 0x81, 0xe5, 0xff, 0xff, 0x3f, 0x00] };
const VEHICLE_FROM_ID: Site = Site { name: "VEHICLE_FROM_ID", rva: 0x00BC_0170, bytes: &[0x81, 0xf9, 0xff, 0xff, 0x01, 0x00, 0x75, 0x03, 0x31, 0xc0, 0xc3, 0x48, 0x8b, 0x15, 0x46, 0xe7, 0xff, 0x09] };
/// Pins the vehicle model pool (`mov rdx, [rip+X]`).
const VEHICLE_MODEL_HASH_AT: Site = Site { name: "VEHICLE_MODEL_HASH_AT", rva: 0x04AA_C670, bytes: &[0x56, 0x57, 0x48, 0x8b, 0x15, 0xc7, 0xd5, 0xa0, 0x05, 0x31, 0xc0, 0x39, 0x4a, 0x10, 0x76, 0x7a, 0x44, 0x8b, 0x42, 0x0c, 0x45, 0x85, 0xc0, 0x74] };
const TEXT_GET_STRING: Site = Site { name: "TEXT_GET_STRING", rva: 0x010F_BF80, bytes: &[0x48, 0x83, 0xec, 0x28, 0x41, 0x89, 0xd0, 0x89, 0xca, 0x48, 0x8d, 0x4c, 0x24, 0x20, 0x48, 0xb8, 0x00, 0x00, 0x00, 0x00, 0xff, 0xff, 0xff, 0xff] };
const PED_INTO_VEHICLE: Site = Site { name: "PED_INTO_VEHICLE", rva: 0x04C0_3280, bytes: &[0x41, 0x57, 0x41, 0x56, 0x56, 0x57, 0x55, 0x53, 0x48, 0x83, 0xec, 0x38, 0x44, 0x89, 0xcd, 0x45, 0x89, 0xc6, 0x48, 0x89, 0xd6, 0x49, 0x89, 0xcf] };
const PED_COMPONENT_71: Site = Site { name: "PED_COMPONENT_71", rva: 0x04DD_7540, bytes: &[0x89, 0xc8, 0x25, 0x00, 0x00, 0x3e, 0x00, 0x3d, 0x00, 0x00, 0x06, 0x00, 0x75, 0x3a, 0x81, 0xe1] };
const CVEHICLE_SET_HEADING: Site = Site { name: "CVEHICLE_SET_HEADING", rva: 0x05CA_E750, bytes: &[0x56, 0x57, 0x48, 0x83, 0xec, 0x28, 0x48, 0x89, 0xce, 0xe8, 0x12, 0xbf, 0xd8, 0xfb, 0x8b, 0xbe, 0x9c, 0x00, 0x00, 0x00, 0x89, 0xf9, 0xe8, 0xa5] };
const VEHICLE_PLACE_ON_GROUND: Site = Site { name: "VEHICLE_PLACE_ON_GROUND", rva: 0x01CC_8570, bytes: &[0x56, 0x53, 0x48, 0x81, 0xec, 0x18, 0x01, 0x00, 0x00, 0xc5, 0xfa, 0x10, 0x05, 0x57, 0xe9, 0x2f, 0x04, 0xc5, 0xfb, 0x10, 0x0d, 0x37, 0x16, 0x49] };
const PHYSICS_COMPONENT: Site = Site { name: "PHYSICS_COMPONENT", rva: 0x050B_B780, bytes: &[0xb8, 0x11, 0x05, 0x00, 0x00, 0x48, 0x8d, 0x15, 0x24, 0x3c, 0xb0, 0x05, 0xc4, 0xe2, 0x78, 0xf7, 0xc1, 0x4c, 0x69, 0xc0, 0x38, 0x02, 0x00, 0x00] };
const PHYSICS_SET_VELOCITY: Site = Site { name: "PHYSICS_SET_VELOCITY", rva: 0x001E_3B80, bytes: &[0x56, 0x57, 0x48, 0x83, 0xec, 0x48, 0x48, 0x8b, 0x41, 0x08, 0x48, 0x89, 0xce, 0x48, 0x89, 0xd7, 0x48, 0x83, 0xe0, 0xf0, 0x48, 0x8b, 0x48, 0x38] };
const HEALTH_COMPONENT_CREATE: Site = Site { name: "HEALTH_COMPONENT_CREATE", rva: 0x01A6_1C00, bytes: &[0x56, 0x57, 0x48, 0x83, 0xec, 0x48, 0x48, 0x89, 0xcf, 0x8b, 0x8a, 0x9c, 0x00, 0x00, 0x00, 0x48, 0x89, 0xd6, 0xe8, 0x29, 0x7a, 0x5e, 0x03, 0x48] };
/// Pins the item definition registry (`mov rax, [rip+X]`).
const ITEMDEF_REGISTRY_READ: Site = Site { name: "ITEMDEF_REGISTRY_READ", rva: 0x0333_9ED9, bytes: &[0x48, 0x8b, 0x05, 0xc0, 0xd6, 0x87, 0x07] };
const ITEMDEF_NAME_LABEL: Site = Site { name: "ITEMDEF_NAME_LABEL", rva: 0x0306_1EF0, bytes: &[0x56, 0x57, 0x53, 0x48, 0x83, 0xec, 0x20, 0x44, 0x89, 0xc3, 0x48, 0x89, 0xd7, 0x89, 0xce, 0x89, 0x0a, 0xe8, 0x0a, 0xca, 0x8d, 0xfd, 0x84, 0xc0] };
const INV_CAN_ADD_WEAPON: Site = Site { name: "INV_CAN_ADD_WEAPON", rva: 0x02EC_72C0, bytes: &[0x41, 0x57, 0x41, 0x56, 0x56, 0x57, 0x55, 0x53, 0x48, 0x83, 0xec, 0x48, 0x8b, 0x6a, 0x20, 0x48, 0x89, 0xce, 0x48, 0x8b, 0x0d, 0xc7, 0x02, 0xcf] };
const WEAPON_INFO_FIND: Site = Site { name: "WEAPON_INFO_FIND", rva: 0x0008_1790, bytes: &[0x41, 0x57, 0x41, 0x56, 0x41, 0x54, 0x56, 0x57, 0x53, 0x48, 0x83, 0xec, 0x28, 0x85, 0xc9, 0x0f] };
const INV_ADD_WEAPON: Site = Site { name: "INV_ADD_WEAPON", rva: 0x02EE_4C60, bytes: &[0x41, 0x57, 0x41, 0x56, 0x41, 0x55, 0x41, 0x54, 0x56, 0x57, 0x55, 0x53, 0x48, 0x81, 0xec, 0xd8] };
/// Applies one inventory record (0xD8 bytes) to the inventory's item map: (map = [inventory+0x10], inventory,
/// &u32 key, record) -> taken. An existing item (found by the record's 16-byte id) has its amount set and the
/// change announced (image+0xCEE6D0, then the change event at image+0xFC99F0); a missing one is made
/// (image+0xCEE290); amount 0 removes it. The mailbox's money goes through it (2 Dec 2026).
const INV_APPLY_RECORD: Site = Site { name: "INV_APPLY_RECORD", rva: 0x00CE_E0B0, bytes: &[0x41, 0x57, 0x41, 0x56, 0x41, 0x55, 0x41, 0x54, 0x56, 0x57, 0x55, 0x53, 0x48, 0x83, 0xec, 0x48, 0x48, 0x8d, 0xb1, 0x90, 0x00, 0x00, 0x00] };
const INV_FIND_ITEM_BY_DEF: Site = Site { name: "INV_FIND_ITEM_BY_DEF", rva: 0x01AE_EB20, bytes: &[0x41, 0x56, 0x56, 0x57, 0x55, 0x53, 0x48, 0x81, 0xec, 0xd0, 0x00, 0x00, 0x00, 0x48, 0x89, 0xd6] };
const EQUIP_INVENTORY_WEAPON: Site = Site { name: "EQUIP_INVENTORY_WEAPON", rva: 0x04AA_3160, bytes: &[0x41, 0x57, 0x41, 0x56, 0x41, 0x54, 0x56, 0x57, 0x53, 0x48, 0x83, 0xec, 0x48, 0x48, 0x85, 0xc9] };
const EQUIP_COMPONENT: Site = Site { name: "EQUIP_COMPONENT", rva: 0x050E_1520, bytes: &[0x89, 0xc8, 0x25, 0x00, 0x00, 0x3e, 0x00, 0x3d, 0x00, 0x00, 0x06, 0x00, 0x75, 0x3a, 0x81, 0xe1] };
const EQUIP_REQUEST: Site = Site { name: "EQUIP_REQUEST", rva: 0x0053_2B80, bytes: &[0x48, 0x83, 0xec, 0x68, 0xc4, 0xc1, 0x7c, 0x10, 0x01, 0x48, 0x8d, 0x44, 0x24, 0x30, 0xc5, 0xfc] };
const PED_WEAPON_MGR_COMPONENT: Site = Site { name: "PED_WEAPON_MGR_COMPONENT", rva: 0x04F3_A1D0, bytes: &[0x89, 0xc8, 0x25, 0x00, 0x00, 0x3e, 0x00, 0x3d, 0x00, 0x00, 0x06, 0x00, 0x75, 0x3a, 0x81, 0xe1] };
const CLOCK_SET_TIME: Site = Site { name: "CLOCK_SET_TIME", rva: 0x01AB_9B20, bytes: &[0x56, 0x57, 0x53, 0x48, 0x83, 0xec, 0x50, 0xc5, 0xfc, 0x10, 0x05, 0x91, 0x32, 0x0a, 0x09, 0x45, 0x89, 0xc1, 0x41, 0x89, 0xd0, 0x89, 0xca, 0x48] };
const CLOCK_IS_PAUSED: Site = Site { name: "CLOCK_IS_PAUSED", rva: 0x0301_3890, bytes: &[0x8a, 0x05, 0x9b, 0xc7, 0x2c, 0x06, 0x0a, 0x05, 0xc4, 0x0c, 0xff, 0x04, 0x24, 0x01, 0xc3] };
const WEATHER_INDEX: Site = Site { name: "WEATHER_INDEX", rva: 0x01CD_5210, bytes: &[0x8b, 0x05, 0xbe, 0x0c, 0xe7, 0x08, 0x48, 0x85, 0xc0, 0x74, 0x1d, 0x48, 0x8b, 0x15, 0xb6, 0x0c, 0xe7, 0x08, 0x45, 0x31, 0xc0, 0x42, 0x39, 0x0c] };
const WEATHER_TYPES_READ: Site = Site { name: "WEATHER_TYPES_READ", rva: 0x01CD_5238, bytes: &[0x8b, 0x15, 0x42, 0x0c, 0xe7, 0x08, 0xb8, 0xff, 0xff, 0xff, 0xff, 0x48, 0x85, 0xd2, 0x74, 0x1b, 0x4c, 0x8b, 0x0d, 0x69, 0x0c, 0xe7, 0x08] };
const WEATHER_RESET_FORCED: Site = Site { name: "WEATHER_RESET_FORCED", rva: 0x0237_0E20, bytes: &[0x31, 0xc0, 0x89, 0x05, 0x98, 0x53, 0x7d, 0x08, 0xc6, 0x05, 0x97, 0x53, 0x7d, 0x08, 0x00, 0x84, 0xc9, 0x75, 0x06, 0x8b, 0x05, 0x8f, 0x53, 0x7d] };
const WEATHER_SET_NOW_PERSIST: Site = Site { name: "WEATHER_SET_NOW_PERSIST", rva: 0x0237_1E60, bytes: &[0x56, 0x57, 0x48, 0x83, 0xec, 0x28, 0x39, 0x0d, 0x14, 0x40, 0x7d, 0x08, 0x76, 0x4f, 0x89, 0xd6, 0x89, 0xcf, 0xe8, 0xc9, 0xea, 0xff, 0xff, 0x89] };
const WEATHER_CLEAR_PERSIST: Site = Site { name: "WEATHER_CLEAR_PERSIST", rva: 0x0237_0E70, bytes: &[0x48, 0x83, 0xec, 0x28, 0xc5, 0xf0, 0x57, 0xc9, 0xb9, 0xff, 0xff, 0xff, 0xff, 0x41, 0xb0, 0x01, 0xc7, 0x05, 0x42, 0x53, 0x7d, 0x08, 0xff, 0xff] };
const TIME_SCALE_SET: Site = Site { name: "TIME_SCALE_SET", rva: 0x03E9_57B0, bytes: &[0x48, 0x83, 0xec, 0x18, 0xc5, 0xf8, 0x29, 0x34, 0x24, 0x80, 0x3d, 0xb8, 0x2a, 0xa6, 0x05, 0x00, 0x75, 0x7b, 0xc5, 0xfa, 0x11, 0x05, 0x2a, 0x31] };
const WAYPOINT_MGR_READ: Site = Site { name: "WAYPOINT_MGR_READ", rva: 0x00D8_A760, bytes: &[0x48, 0x8b, 0x05, 0x01, 0x1b, 0x77, 0x06, 0xc3] };
const GROUND_Z: Site = Site { name: "GROUND_Z", rva: 0x019A_FE80, bytes: &[0x56, 0x57, 0x48, 0x83, 0xec, 0x38, 0xc5, 0xf8, 0x28, 0x01, 0xc4, 0xe2, 0x79, 0x18, 0x0d, 0xb9, 0x70, 0x61, 0x04, 0xc4, 0xe2, 0x79, 0x18, 0x15] };
const HEIGHTMAP_HEIGHT: Site = Site { name: "HEIGHTMAP_HEIGHT", rva: 0x04E7_8810, bytes: &[0x56, 0x57, 0x53, 0x48, 0x81, 0xec, 0x80, 0x00, 0x00, 0x00, 0xc5, 0x78, 0x29, 0x54, 0x24, 0x70, 0xc5, 0x78, 0x29, 0x4c, 0x24, 0x60, 0xc5, 0x78] };
const VEHICLE_DELETE: Site = Site { name: "VEHICLE_DELETE", rva: 0x009E_A7E0, bytes: &[0x56, 0x48, 0x83, 0xec, 0x20, 0x48, 0x89, 0xce, 0x8b, 0x89, 0x9c, 0x00, 0x00, 0x00, 0xe8, 0x4d, 0xbb, 0x3c, 0x04, 0x48, 0x85, 0xc0, 0x74, 0x12] };
const PED_DELETE: Site = Site { name: "PED_DELETE", rva: 0x0124_D700, bytes: &[0x56, 0x48, 0x83, 0xec, 0x20, 0x48, 0x89, 0xce, 0x48, 0x85, 0xc9, 0x74, 0x08, 0x48, 0x89, 0xf1, 0xe8, 0xbb, 0x87, 0x25, 0x01, 0x48, 0x85, 0xf6] };
const PED_CAN_BE_DELETED: Site = Site { name: "PED_CAN_BE_DELETED", rva: 0x004C_8910, bytes: &[0x48, 0x83, 0xec, 0x28, 0xc5, 0xf9, 0x6e, 0xc2, 0x44, 0x8a, 0x5c, 0x24, 0x50, 0x8a, 0x44, 0x24, 0x60, 0x44, 0x8a, 0x54, 0x24, 0x58, 0x48, 0x8d] };
const ENTITY_SCRIPT_OWNER: Site = Site { name: "ENTITY_SCRIPT_OWNER", rva: 0x00B8_2E60, bytes: &[0x48, 0x83, 0xec, 0x28, 0xe8, 0x37, 0x91, 0x2b, 0x04, 0x8b, 0x15, 0xcd, 0x09, 0xf6, 0x09, 0x48, 0x89, 0xc1, 0xe8, 0xb9, 0xc5, 0x30, 0x04, 0x48] };
const VEHICLE_NONRANDOM_OCCUPANT: Site = Site { name: "VEHICLE_NONRANDOM_OCCUPANT", rva: 0x002F_AE00, bytes: &[0x41, 0x56, 0x56, 0x57, 0x55, 0x53, 0x48, 0x83, 0xec, 0x20, 0xe8, 0x71, 0x89, 0xbb, 0x04, 0x31, 0xff, 0x48, 0x85, 0xc0, 0x74, 0x45, 0x48, 0x8b] };
/// Not a function: named in the broken list when the ped class's `SetPosition` slot is not where VIper says.
const SET_POSITION_SLOT: Site = Site { name: "SET_POSITION_SLOT", rva: 0, bytes: &[] };

// --- The game's script natives -----------------------------------------------------------------------
//
// The script VM calls a native's handler directly (image+0x3de750e, `call r15`: the base at image+0x98c1810
// plus the offset the script holds) with a context {arguments, results, argument cells, result cells}; an
// entity is 16 bytes (two cells), as ENTITY_TO_SCRIPT_HANDLE writes it. Each handler starts by checking the
// argument count (`cmp dword ptr [rcx+10h], 0`) and holds its own 64-bit hash, which it writes on error: both
// are checked at install, so a handler that moved turns its cheat off. Handlers and names from rage.tools'
// table for this build (github.com/ragetools/rage.tools, its handler table for this build) and the NativeDB of
// ScriptHook VI (github.com/adraenor/scripthook-vi, CC BY 4.0), which called the non-async ones the same way.

/// A native: its handler's offset in the image and the hash the handler holds.
#[derive(Clone, Copy)]
struct Native {
    site: Site,
    hash: u64,
}

const fn native(name: &'static str, rva: u32, hash: u64) -> Native {
    Native { site: Site { name, rva, bytes: &[] }, hash }
}

/// (ped, target, 0, 16, 0, 0): the ped fights the target.
const TASK_COMBAT_PED: Native = native("TASK_COMBAT_PED", 0x044C_4990, 0xF845_3B7B_0E99_1B7B);
/// (ped, collection, 0x066532DD): the weapons of a weapon collection, a few seconds later.
const GIVE_WEAPON_COLLECTION_TO_PED: Native = native("_GIVE_WEAPON_COLLECTION_TO_PED", 0x04A8_7EA0, 0x338D_A2FB_7665_FB50);
/// (ped, attribute, on).
const SET_PED_COMBAT_ATTRIBUTES: Native = native("SET_PED_COMBAT_ATTRIBUTES", 0x03CD_7A40, 0xF86A_1FE6_6088_6B8C);
/// (ped, on): the ped ignores what happens around it and keeps its task.
const SET_BLOCKING_OF_NON_TEMPORARY_EVENTS: Native = native("SET_BLOCKING_OF_NON_TEMPORARY_EVENTS", 0x04BD_5CB0, 0x9268_240B_6075_56B2);
/// (ped, on).
const SET_PED_KEEP_TASK: Native = native("SET_PED_KEEP_TASK", 0x04BD_95E0, 0xF043_FD10_68E2_C789);
/// (model as its 64-bit key, false): the model is streamed in.
const REQUEST_MODEL: Native = native("REQUEST_MODEL", 0x0446_1060, 0x9DB9_03CF_05D7_01C5);
/// (multiplier, a float cell), each frame: the ambient population only (what missions make is theirs).
const AMBIENT_PED_DENSITY: Native = native("_SET_AMBIENT_PED_DENSITY_MULTIPLIER_THIS_FRAME", 0x04BD_BD40, 0x1DF5_91DA_54F2_AAC0);
const SCENARIO_PED_DENSITY: Native = native("SET_SCENARIO_PED_DENSITY_MULTIPLIER_THIS_FRAME", 0x04BD_B5E0, 0x5E3F_C767_85AA_9EBC);
const VEHICLE_DENSITY: Native = native("SET_VEHICLE_DENSITY_MULTIPLIER_THIS_FRAME", 0x04A9_2990, 0x03D8_4ECC_9F9C_8B14);
const RANDOM_VEHICLE_DENSITY: Native = native("SET_RANDOM_VEHICLE_DENSITY_MULTIPLIER_THIS_FRAME", 0x04A9_0FD0, 0x6F1E_15F3_E06E_2BBB);
const PARKED_VEHICLE_DENSITY: Native = native("SET_PARKED_VEHICLE_DENSITY_MULTIPLIER_THIS_FRAME", 0x04A9_08C0, 0xC729_E2B5_0120_5689);
// The new cheats' natives. An entity is a 16-byte script handle (two cells) and a vector is two cells (x, y, z, 0
// as floats) in this game's natives, which is why each takes one or two cells more than its GTA V namesake.
const SET_PED_CAN_RAGDOLL: Native = native("SET_PED_CAN_RAGDOLL", 0x04BD_83B0, 0xA95A_B1D5_4ED7_C88F);
const SET_ENTITY_VISIBLE: Native = native("SET_ENTITY_VISIBLE", 0x03C1_4F80, 0x37B2_7ED0_E86B_4B03);
const SET_VEHICLE_TYRES_CAN_BURST: Native = native("SET_VEHICLE_TYRES_CAN_BURST", 0x04A9_4D40, 0xCAEF_901A_142F_5B16);
const SET_VEHICLE_FIXED: Native = native("SET_VEHICLE_FIXED", 0x04A9_3300, 0x562E_51A9_867E_ED7D);
const ADD_EXPLOSION: Native = native("ADD_EXPLOSION", 0x03C0_4930, 0x6256_DACF_8290_A709);
const EXPLODE_VEHICLE: Native = native("EXPLODE_VEHICLE", 0x04A8_1600, 0x13A8_9628_8A23_1261);
const EXPLODE_PED_HEAD: Native = native("EXPLODE_PED_HEAD", 0x04BC_F150, 0x5C72_F0C5_D2FA_312C);
const SET_PED_MAX_TIME_UNDERWATER: Native = native("SET_PED_MAX_TIME_UNDERWATER", 0x04BD_9A50, 0xD726_1ADD_945B_D73A);
const MODIFY_VEHICLE_TOP_SPEED: Native = native("MODIFY_VEHICLE_TOP_SPEED", 0x04A8_BE20, 0x8B35_3295_CA52_6C73);
const SET_PED_AS_GROUP_MEMBER: Native = native("SET_PED_AS_GROUP_MEMBER", 0x04BD_7B80, 0x9A24_CE4A_60CB_7F01);
const GET_PED_GROUP_INDEX: Native = native("GET_PED_GROUP_INDEX", 0x04BC_C890, 0x4B18_598A_0E9D_1ECC);
const IS_PED_JUMPING: Native = native("IS_PED_JUMPING", 0x04BD_0EA0, 0xFF5F_4068_3125_43A6);
const SET_ENTITY_VELOCITY: Native = native("SET_ENTITY_VELOCITY", 0x03C1_4F10, 0x9169_2E90_E366_4484);
// Ideas and flag numbers from Open Menyoo (GPL-3.0, https://github.com/MystifiedSky/Open-Menyoo-dx12), called here
// through the game's own natives.
/// (ped, state: 0 the game's, 1 never knocked off).
const SET_PED_CAN_BE_KNOCKED_OFF_VEHICLE: Native = native("SET_PED_CAN_BE_KNOCKED_OFF_VEHICLE", 0x04BF_8DA0, 0xE4B8_83B7_859A_CA96);
/// (ped, flag, on).
const SET_PED_CONFIG_FLAG: Native = native("SET_PED_CONFIG_FLAG", 0x04BD_8670, 0x40BE_3B9C_E6EC_01B3);
/// (entity, alpha 0-255, skin).
const SET_ENTITY_ALPHA: Native = native("SET_ENTITY_ALPHA", 0x03C1_2E30, 0xE261_8458_F208_96D4);
const RESET_ENTITY_ALPHA: Native = native("RESET_ENTITY_ALPHA", 0x03C1_1D20, 0xB886_2654_8BB4_610B);
/// (speed in m/s).
const SET_WIND_SPEED: Native = native("SET_WIND_SPEED", 0x03E9_21A0, 0x23FB_5660_2FF3_D27D);
/// (ped, duration ms, facing ped, time to face ms, flags).
const TASK_HANDS_UP: Native = native("TASK_HANDS_UP", 0x044C_6A30, 0x8658_06EF_0D15_4CE6);
/// (ped, duration ms, ped to cower from, 0).
const TASK_COWER: Native = native("TASK_COWER", 0x044C_4A80, 0x716F_71EA_C14E_0161);
/// (rotation order) -> pitch, roll, yaw in degrees.
const GET_GAMEPLAY_CAM_ROT: Native = native("GET_GAMEPLAY_CAM_ROT", 0x03CD_1FC0, 0xA7D6_A859_FDAD_2D4A);
// The third batch (2 Dec 2026), each handler read in the exe for its cells: an entity (two cells) then a flag or a
// float at +0x10; the drunk one a flag then a float; the player's own ones a player number (0, the one player).
const SET_ENTITY_INVINCIBLE: Native = native("SET_ENTITY_INVINCIBLE", 0x03C1_4370, 0x3BD9_0347_5A3C_78C9);
const SET_VEHICLE_CAN_BE_VISIBLY_DAMAGED: Native = native("SET_VEHICLE_CAN_BE_VISIBLY_DAMAGED", 0x04A9_2270, 0x17EE_ABE3_B407_ECE5);
const SET_VEHICLE_STRONG: Native = native("SET_VEHICLE_STRONG", 0x04A9_49C0, 0x3607_7FC2_54CE_AAEA);
const SET_VEHICLE_WHEELS_CAN_BREAK: Native = native("SET_VEHICLE_WHEELS_CAN_BREAK", 0x04A9_4F50, 0xFD8A_0488_7C6E_C83B);
const SET_VEHICLE_DIRT_LEVEL: Native = native("SET_VEHICLE_DIRT_LEVEL", 0x04A9_2AA0, 0x116E_A2F5_8A73_CB9F);
const SET_VEHICLE_MUD_LEVEL: Native = native("_SET_VEHICLE_MUD_LEVEL", 0x04A9_06D0, 0x9B34_CD75_B2EA_1B68);
const SET_VEHICLE_IS_STOLEN: Native = native("SET_VEHICLE_IS_STOLEN", 0x04A9_3AF0, 0x200D_A365_93CD_037E);
const SET_VEHICLE_HAS_BEEN_OWNED_BY_PLAYER: Native = native("SET_VEHICLE_HAS_BEEN_OWNED_BY_PLAYER", 0x04A9_35A0, 0x12C6_863A_44A5_C057);
const SET_VEHICLE_INFLUENCES_WANTED_LEVEL: Native = native("SET_VEHICLE_INFLUENCES_WANTED_LEVEL", 0x04A9_3970, 0x02AF_E25D_3E7B_D0BF);
/// (vehicle, state): 1 unlocked, as the scripts use it.
const SET_VEHICLE_DOORS_LOCKED: Native = native("SET_VEHICLE_DOORS_LOCKED", 0x04A9_2FE0, 0xF8A2_AA26_6908_7595);
/// (ped, on, how drunk 0..1).
const SET_PED_DRUNKNESS: Native = native("_SET_PED_DRUNKNESS", 0x04BD_8C40, 0xA4FB_052C_BF93_30AA);
const SET_PED_GRAVITY: Native = native("SET_PED_GRAVITY", 0x04BD_8F40, 0x4952_69F5_600B_B849);
const SET_EVERYONE_IGNORE_PLAYER: Native = native("SET_EVERYONE_IGNORE_PLAYER", 0x03E9_0490, 0x76DA_47AD_CB9C_F589);
/// (player number, multiplier).
const SET_PLAYER_HEALTH_RECHARGE_MULTIPLIER: Native = native("SET_PLAYER_HEALTH_RECHARGE_MULTIPLIER", 0x0450_7FD0, 0x1430_8F21_7766_3DBB);
/// (player's ped), each frame.
const SET_ALL_RANDOM_PEDS_FLEE_THIS_FRAME: Native = native("SET_ALL_RANDOM_PEDS_FLEE_THIS_FRAME", 0x03E9_0040, 0xD0E2_14F5_2A3E_6759);
/// (player's ped), each frame; GTA VI native data: https://gta6.gg/natives/0x8192C08DE98AD255
const SET_ALL_NEUTRAL_RANDOM_PEDS_FLEE_THIS_FRAME: Native = native("SET_ALL_NEUTRAL_RANDOM_PEDS_FLEE_THIS_FRAME", 0x03E8_FE80, 0x8192_C08D_E98A_D255);
/// (centre as a vector, radius).
const STOP_FIRE_IN_RANGE: Native = native("STOP_FIRE_IN_RANGE", 0x03C1_74E0, 0x42BD_E8F7_24C7_0DB8);
const CANCEL_ALL_POLICE_REPORTS: Native = native("CANCEL_ALL_POLICE_REPORTS", 0x04BF_26C0, 0x898F_4E90_4B06_F050);
/// (ped, 0..1).
const SET_PED_WETNESS_AMOUNT: Native = native("_SET_PED_WETNESS_AMOUNT", 0x04BD_AAC0, 0x8F17_5D34_0630_0A44);
/// (script name's joaat) -> whether the game has such a script.
const DOES_SCRIPT_WITH_NAME_HASH_EXIST: Native = native("DOES_SCRIPT_WITH_NAME_HASH_EXIST", 0x0446_8C70, 0x609D_7D7B_5CB1_768B);
const DENSITY: [Native; 5] = [AMBIENT_PED_DENSITY, SCENARIO_PED_DENSITY, VEHICLE_DENSITY, RANDOM_VEHICLE_DENSITY, PARKED_VEHICLE_DENSITY];
const GET_ENTITY_SPEED: Native = native("GET_ENTITY_SPEED", 0x03C0_A900, 0x5ACC_207E_0494_5AEF);
const NATIVES: [Native; 53] = [
    GET_ENTITY_SPEED,
    SET_ENTITY_INVINCIBLE, SET_VEHICLE_CAN_BE_VISIBLY_DAMAGED, SET_VEHICLE_STRONG, SET_VEHICLE_WHEELS_CAN_BREAK, SET_VEHICLE_DIRT_LEVEL,
    SET_VEHICLE_MUD_LEVEL, SET_VEHICLE_IS_STOLEN, SET_VEHICLE_HAS_BEEN_OWNED_BY_PLAYER, SET_VEHICLE_INFLUENCES_WANTED_LEVEL, SET_VEHICLE_DOORS_LOCKED,
    SET_PED_DRUNKNESS, SET_PED_GRAVITY, SET_EVERYONE_IGNORE_PLAYER, SET_PLAYER_HEALTH_RECHARGE_MULTIPLIER, SET_ALL_RANDOM_PEDS_FLEE_THIS_FRAME,
    STOP_FIRE_IN_RANGE, CANCEL_ALL_POLICE_REPORTS, SET_PED_WETNESS_AMOUNT, DOES_SCRIPT_WITH_NAME_HASH_EXIST,
    REQUEST_MODEL, TASK_COMBAT_PED, GIVE_WEAPON_COLLECTION_TO_PED, SET_PED_COMBAT_ATTRIBUTES, SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, SET_PED_KEEP_TASK,
    AMBIENT_PED_DENSITY, SCENARIO_PED_DENSITY, VEHICLE_DENSITY, RANDOM_VEHICLE_DENSITY, PARKED_VEHICLE_DENSITY,
    SET_PED_CAN_RAGDOLL, SET_ENTITY_VISIBLE, SET_VEHICLE_TYRES_CAN_BURST, SET_VEHICLE_FIXED, ADD_EXPLOSION, EXPLODE_VEHICLE, EXPLODE_PED_HEAD,
    SET_PED_MAX_TIME_UNDERWATER, MODIFY_VEHICLE_TOP_SPEED, SET_PED_AS_GROUP_MEMBER, GET_PED_GROUP_INDEX, IS_PED_JUMPING, SET_ENTITY_VELOCITY,
    SET_PED_CAN_BE_KNOCKED_OFF_VEHICLE, SET_PED_CONFIG_FLAG, SET_ENTITY_ALPHA, RESET_ENTITY_ALPHA, SET_WIND_SPEED, TASK_HANDS_UP, TASK_COWER,
    GET_GAMEPLAY_CAM_ROT, SET_ALL_NEUTRAL_RANDOM_PEDS_FLEE_THIS_FRAME,
];
/// The type constant `_GIVE_WEAPON_COLLECTION_TO_PED` takes last (the scripts' own form).
const COLLECTION_TYPE: u64 = 0x0665_32DD;
/// Weapon collections the game's scripts pass (ScriptHook VI's tally): each person gets one, in turn.
const COLLECTIONS: [u32; 26] = [
    0xAFEF_2A99, 0x8DB3_5C42, 0xADBC_0C67, 0x34C4_B39F, 0x8085_641C, 0xF2B9_74F6, 0x9311_DED4, 0x836B_DE17, 0x6741_638E,
    0xA44F_E437, 0x514C_6E15, 0xAD84_84F0, 0xF522_A594, 0x1C4D_8EFB, 0x7048_5B49, 0x73AE_481A, 0x4260_2354, 0xA0C8_8F2D,
    0xB718_0766, 0xD770_8FAD, 0xEDB7_C986, 0x0CA7_21B8, 0xA56B_09F2, 0xF739_D07E, 0x8C64_6009, 0x9311_19C0,
];
/// SET_PED_COMBAT_ATTRIBUTES: always fight, and fight armed people when unarmed (the numbers the scripts use).
const ALWAYS_FIGHT: u64 = 46;
const FIGHT_ARMED_WHEN_UNARMED: u64 = 5;

/// The natives whose handler is not what this build's table says.
pub(super) fn natives_broken(base: usize) -> Vec<&'static str> {
    NATIVES
        .iter()
        .filter(|n| !vi_game::native::handler_ok(base, n.site.rva, n.hash))
        .map(|n| n.site.name)
        .collect()
}

#[repr(C)]
struct CallContext {
    args: *mut u64,
    results: *mut u64,
    arg_cells: u32,
    result_cells: u32,
    /// Room for what the VM's context holds after these (zero).
    rest: [u64; 16],
}

/// Calls a native with its argument cells (no result).
fn call(n: Native, args: &mut [u64]) {
    let mut results = [0u64; 4];
    let mut ctx = CallContext { args: args.as_mut_ptr(), results: results.as_mut_ptr(), arg_cells: args.len() as u32, result_cells: 0, rest: [0; 16] };
    // SAFETY: the handler's start and hash were checked at install; the context is what the VM passes.
    let f: extern "C" fn(*mut CallContext) = unsafe { std::mem::transmute(base() + n.site.rva as usize) };
    f(&mut ctx);
}

/// Calls a native and returns its first result cells.
fn call_ret(n: Native, args: &mut [u64], result_cells: u32) -> [u64; 4] {
    let mut results = [0u64; 4];
    let mut ctx = CallContext { args: args.as_mut_ptr(), results: results.as_mut_ptr(), arg_cells: args.len() as u32, result_cells, rest: [0; 16] };
    // SAFETY: as in `call`.
    let f: extern "C" fn(*mut CallContext) = unsafe { std::mem::transmute(base() + n.site.rva as usize) };
    f(&mut ctx);
    results
}

/// A float in a cell.
fn fcell(v: f32) -> u64 {
    u64::from(v.to_bits())
}

/// A vector in two cells (x, y; z, 0).
fn vcells(v: [f32; 3]) -> [u64; 2] {
    [u64::from(v[0].to_bits()) | u64::from(v[1].to_bits()) << 32, u64::from(v[2].to_bits())]
}

/// The 16-byte script handle of an entity (two cells).
fn handle(ent: usize) -> Option<[u64; 2]> {
    let mut h = [0u64; 2];
    game!(super::ENTITY_TO_SCRIPT_HANDLE, fn(usize, *mut [u64; 2], i32))(ent, &mut h, 2);
    (h[0] != 0).then_some(h)
}

/// The people around the player (not the player), nearest first, at most `most`.
fn people_around(ped: usize, radius: f32, most: usize) -> Vec<usize> {
    let Some(c) = position(ped) else { return Vec::new() };
    let d = |p: usize| position(p).map_or(f32::MAX, |q| (q[0] - c[0]).powi(2) + (q[1] - c[1]).powi(2) + (q[2] - c[2]).powi(2));
    let mut all: Vec<usize> = live(super::PED_POOL).into_iter().filter(|&p| p != ped && near(p, c, radius)).collect();
    all.sort_by(|&a, &b| d(a).total_cmp(&d(b)));
    all.truncate(most);
    all
}

/// Makes `who` fight `target` (both script handles) and keep at it.
fn fight(who: [u64; 2], target: [u64; 2]) {
    for attribute in [ALWAYS_FIGHT, FIGHT_ARMED_WHEN_UNARMED] {
        call(SET_PED_COMBAT_ATTRIBUTES, &mut [who[0], who[1], attribute, 1]);
    }
    call(SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, &mut [who[0], who[1], 1]);
    call(TASK_COMBAT_PED, &mut [who[0], who[1], target[0], target[1], 0, 16, 0, 0]);
    call(SET_PED_KEEP_TASK, &mut [who[0], who[1], 1]);
}

/// What [`super::install`] compares.
pub(super) const SITES: &[Site] = &[
    GET_ARCHETYPE_FROM_HASH, HAS_MODEL_LOADED, VEHICLE_FROM_ID, VEHICLE_MODEL_HASH_AT, TEXT_GET_STRING, PED_INTO_VEHICLE, PED_COMPONENT_71,
    CVEHICLE_SET_HEADING, VEHICLE_PLACE_ON_GROUND, PHYSICS_COMPONENT, PHYSICS_SET_VELOCITY, HEALTH_COMPONENT_CREATE,
    ITEMDEF_REGISTRY_READ, ITEMDEF_NAME_LABEL, INV_CAN_ADD_WEAPON, WEAPON_INFO_FIND, INV_ADD_WEAPON, INV_FIND_ITEM_BY_DEF, INV_APPLY_RECORD,
    EQUIP_INVENTORY_WEAPON, EQUIP_COMPONENT, EQUIP_REQUEST, PED_WEAPON_MGR_COMPONENT, CLOCK_SET_TIME, CLOCK_IS_PAUSED,
    WEATHER_INDEX, WEATHER_TYPES_READ, WEATHER_RESET_FORCED, WEATHER_SET_NOW_PERSIST, WEATHER_CLEAR_PERSIST,
    TIME_SCALE_SET, WAYPOINT_MGR_READ, GROUND_Z, HEIGHTMAP_HEIGHT, VEHICLE_DELETE, PED_DELETE, PED_CAN_BE_DELETED,
    ENTITY_SCRIPT_OWNER, VEHICLE_NONRANDOM_OCCUPANT, naked::GET_PED_METAPED_DATA, naked::IS_BASE_BODY_CAT,
    naked::METAPED_REMOVE_CATEGORIES, naked::IS_PED_PROTAG_MALE, naked::IS_PED_PROTAG_FEMALE, naked::IS_PED_DEAD, naked::GET_METAPED_TYPE,
];

/// The ped class's virtual `SetPosition(entity, float4*, bool, bool, bool warp)` (vehicles have it at the same slot).
const CPED_VTABLE: u32 = 0x062F_7170;
const VT_SET_POSITION: usize = 0x178;
const CPED_SET_POSITION: u32 = 0x052A_E150;
const VT_SET_HEADING: usize = 0x180;

/// The ped class's `SetPosition` slot is where VIper says (checked at install, with the functions).
pub(super) fn slot_broken(base: usize) -> Option<&'static str> {
    let at = rd_u64(base + CPED_VTABLE as usize + VT_SET_POSITION)? as usize;
    (at != base + CPED_SET_POSITION as usize).then_some(SET_POSITION_SLOT.name)
}

// Globals, each pinned by a site above or beside one (VIper's map).
const VEHICLE_POOL: u32 = 0x0ABB_E8C8; // VEHICLE_FROM_ID
const VEHICLE_MODEL_POOL: u32 = 0x0A4B_9C40; // VEHICLE_MODEL_HASH_AT
const ITEMDEF_REGISTRY: u32 = 0x0ABB_75A0; // ITEMDEF_REGISTRY_READ
const GAME_CLOCK: u32 = 0x0AB5_CDC0; // CLOCK_SET_TIME
const CLOCK_PAUSED_BY_SCRIPT: u32 = 0x092E_0031; // CLOCK_IS_PAUSED
const WEATHER_COUNT: u32 = 0x0AB4_5E80; // WEATHER_TYPES_READ
const WEATHER_TYPES: u32 = 0x0AB4_5EB8;
const WEATHER_PERSIST: u32 = 0x0AB4_61CC; // WEATHER_CLEAR_PERSIST
const TIME_WARP_BLOCKED: u32 = 0x098F_8278; // TIME_SCALE_SET
const WAYPOINT_MGR: u32 = 0x074F_C268; // WAYPOINT_MGR_READ
/// The entity-component world (not pinned by an instruction: read and checked for null, as VIper does).
const ECS_WORLD: u32 = 0x0AB5_6E30;

const POSITION: usize = 0x70;
const FORWARD: usize = 0x50;
const ARCHETYPE: usize = 0x20;
const MODEL_HASH: usize = 0x60;
const MODEL_TYPE: usize = 153;
const TYPE_VEHICLE: u8 = 5;
const INVALID_MODEL_ID: u32 = 0x3F_FFFF;
const POPULATION: usize = 0xE8;
const PED_VEHICLE_INFO: usize = 0x1080;
const VEHICLE_DAMAGE_PROOF: usize = 0x2B0;
const DAMAGE_PROOF_ALL: u8 = 0b111;
const WEAPON_MGR_ENABLED: usize = 0x1454;
const WEAPON_MGR_EQUIP_MODE: usize = 0x49;
const ITEM_TYPE_WEAPON: u32 = 0xE68A_4A98;
const HIDDEN_WEAPONS: [u32; 3] = [0x86C4_F67D, 0x0621_0773, 0x3858_6BE1];
/// Items of the weapons registry that are not weapons, by the name the game shows (a ball, a camera, the
/// metal detector, an Easter egg), left out of the lists with those that have no name (internal ones) and
/// UNARMED. (VIper's weapon group, `*(info + 0x10) + 0x2C`, read 0 for every one in a game of 30/11/2026.)
const NOT_WEAPONS: [&str; 13] = [
    "UNARMED", "BASKETBALL", "FOOTBALL", "MINI FOOTBALL", "VOLLEYBALL", "CAMERA", "BINOCULARS", "METAL DETECTOR",
    "FISHING ROD", "GAS CAN", "EASTER EGG", "FLASHLIGHT", "WHEEE DISC",
];
/// How often GIVE ALL WEAPONS gives the next one. 46 to 64 given in one call made the game stop itself in a
/// worker (its fatal-error path at image+0x2215c35, a write to 0) in all three reports of players who used
/// it (0.3.54, 30/11/2026).
const GIVE_EVERY_MS: u64 = 300;
const WEATHER_NAMES: [(u32, &str); 15] = [
    (0x97AA_0A79, "EXTRA SUNNY"),
    (0x36A8_3D84, "CLEAR"),
    (0x30FD_AF5C, "CLOUDS"),
    (0x10DC_F4B5, "SMOG"),
    (0xAE73_7644, "FOGGY"),
    (0xBB89_8D2D, "OVERCAST"),
    (0x54A6_9840, "RAIN"),
    (0xB677_829F, "THUNDER"),
    (0x6DB1_A50D, "CLEARING"),
    (0xA4CA_1326, "NEUTRAL"),
    (0xEFB6_EFF6, "SNOW"),
    (0x27EA_2814, "BLIZZARD"),
    (0x23FB_812B, "LIGHT SNOW"),
    (0xAAC9_C895, "CHRISTMAS"),
    (0xC91A_3202, "HALLOWEEN"),
];

/// Rounds a weapon given has, and noclip speed in metres per second (normal and with Shift).
const AMMO: i32 = 9999;
const NOCLIP_SPEED: [f32; 2] = [8.0, 32.0];
const NOCLIP_PRECISION_SPEED: f32 = 2.0;
/// Toggles backed by natives whose effect expires at the end of the current frame.
const FRAME_TOGGLES: [Toggle; 2] = [Toggle::PeopleFlee, Toggle::NeutralPedsFlee];
pub const SLOW_SCALES: [f32; 4] = [1.0, 0.5, 0.3, 0.15];
const CLEAR_RADIUS: f32 = 80.0;
const BOOST_SPEED: f32 = 45.0;

// --- What the menu asks --------------------------------------------------------------------------

/// Something done once (`super::Action::More`).
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Ask {
    /// A vehicle of this model beside the player (the game's vehicle cheat loads it), and the player in it.
    SpawnVehicle(u64),
    SpawnNpc(u8),
    GiveWeapon(u32),
    /// Every weapon the player can still take.
    GiveAllWeapons,
    ToWaypoint,
    /// To this place of the map (x, y in metres), put on the ground there: the watch file's `goto` (tests).
    GoTo(i32, i32),
    /// 10 metres ahead (with the vehicle, when in one).
    Ahead,
    SavePlace,
    GoPlace(usize),
    Flip,
    Boost,
    Brake,
    /// The clock to this hour.
    Hour(u32),
    /// This weather, held (`None`: the weather changes by itself again).
    Weather(Option<u32>),
    /// The ambient people and vehicles around removed (a few seconds).
    ClearArea,
    /// A weapon in the hands of everyone around.
    ArmEveryone,
    /// Everyone around fights someone else around.
    Riot,
    /// Everyone around fights the player.
    EveryoneAttacksYou,
    /// The vehicles around thrown into the air.
    LaunchCars,
    /// The people around thrown into the air.
    LaunchPeople,
    /// The three people nearest join the player's group, armed.
    Bodyguards,
    /// The vehicles around blown up (not the player's).
    ExplodeCars,
    /// An explosion 12 metres ahead.
    ExplosionAhead,
    /// The heads of the people around.
    PopHeads,
    /// Everyone around puts their hands up, facing the player.
    HandsUp,
    /// Everyone around cowers from the player.
    Cower,
    /// The player's vehicle as the player's own: not stolen, no wanted level for it, doors open.
    CarMine,
    /// The doors of the vehicles around unlocked.
    UnlockCars,
    /// The fires around put out.
    PutOutFires,
    /// The police reports on the player called off.
    CallOffPolice,
    /// The player dry.
    DryOff,
    /// Which of the names in [`PROBE`] the game has a script of, in the log (the watch file's `scriptexists`).
    ProbeScripts,
    /// More of an item the player has (by definition hash; the `n`th such item): money is currency_cash.
    AddAmount { hash: u32, amount: i64, n: u8 },
    /// A new item of definition `hash`, `amount` of it, in the container whose id ends in `container`.
    CreateItem { hash: u32, amount: i64, container: u64, slot: u32 },
    /// More of the inventory item whose id ends in `id`.
    AddToId { id: u64, amount: i64, key: u32 },
    /// Every node of the player's inventory in the log (id, container, definition, amount).
    ListInventory,
    /// The inventory map's change listeners in the log.
    ListListeners,
    /// Money in the player's pocket (the cash a pickup adds to).
    AddMoney(i64),
    /// How much of an item each container may hold (the definition's table and the inventory's own), in the
    /// log; with `Some(n)`, each of them set to `n`.
    Capacity { hash: u32, set: Option<u64> },
}

impl Ask {
    pub(super) fn needs(self) -> &'static [Site] {
        match self {
            Ask::SpawnVehicle(_) => &[super::CHEAT_SPAWN_VEHICLE, GET_ARCHETYPE_FROM_HASH, HAS_MODEL_LOADED, REQUEST_MODEL.site, PED_INTO_VEHICLE, VEHICLE_FROM_ID, PED_COMPONENT_71, super::PED_COMPONENT_51],
            Ask::SpawnNpc(_) => &[GROUND_Z, VEHICLE_FROM_ID, PED_COMPONENT_71, super::PED_COMPONENT_51],
            Ask::GiveWeapon(_) | Ask::GiveAllWeapons => &[
                super::INVENTORY_GET, INV_ADD_WEAPON, INV_FIND_ITEM_BY_DEF, EQUIP_INVENTORY_WEAPON, EQUIP_COMPONENT, EQUIP_REQUEST,
                PED_WEAPON_MGR_COMPONENT, WEAPON_INFO_FIND, INV_CAN_ADD_WEAPON, ITEMDEF_REGISTRY_READ, ITEMDEF_NAME_LABEL, TEXT_GET_STRING,
                super::ENTITY_TO_SCRIPT_HANDLE, super::PED_SET_WEAPONS_ENABLED,
            ],
            Ask::ToWaypoint | Ask::GoTo(..) => &[WAYPOINT_MGR_READ, GROUND_Z, HEIGHTMAP_HEIGHT, SET_POSITION_SLOT, VEHICLE_FROM_ID, PED_COMPONENT_71, super::PED_COMPONENT_51, VEHICLE_PLACE_ON_GROUND],
            Ask::Ahead | Ask::GoPlace(_) | Ask::SavePlace => &[SET_POSITION_SLOT, VEHICLE_FROM_ID, PED_COMPONENT_71, super::PED_COMPONENT_51],
            Ask::Flip => &[CVEHICLE_SET_HEADING, VEHICLE_PLACE_ON_GROUND, VEHICLE_FROM_ID, PED_COMPONENT_71, super::PED_COMPONENT_51],
            Ask::Boost | Ask::Brake => &[PHYSICS_COMPONENT, PHYSICS_SET_VELOCITY, VEHICLE_FROM_ID, PED_COMPONENT_71, super::PED_COMPONENT_51],
            Ask::Hour(_) => &[CLOCK_SET_TIME],
            Ask::Weather(_) => &[WEATHER_INDEX, WEATHER_TYPES_READ, WEATHER_RESET_FORCED, WEATHER_SET_NOW_PERSIST, WEATHER_CLEAR_PERSIST],
            Ask::ArmEveryone => &[GIVE_WEAPON_COLLECTION_TO_PED.site, super::ENTITY_TO_SCRIPT_HANDLE],
            Ask::Riot | Ask::EveryoneAttacksYou => &[
                TASK_COMBAT_PED.site, SET_PED_COMBAT_ATTRIBUTES.site, SET_BLOCKING_OF_NON_TEMPORARY_EVENTS.site, SET_PED_KEEP_TASK.site,
                super::ENTITY_TO_SCRIPT_HANDLE,
            ],
            Ask::LaunchCars => &[PHYSICS_COMPONENT, PHYSICS_SET_VELOCITY, VEHICLE_FROM_ID, PED_COMPONENT_71, super::PED_COMPONENT_51],
            Ask::Bodyguards => &[GET_PED_GROUP_INDEX.site, SET_PED_AS_GROUP_MEMBER.site, GIVE_WEAPON_COLLECTION_TO_PED.site, super::ENTITY_TO_SCRIPT_HANDLE],
            Ask::ExplodeCars => &[EXPLODE_VEHICLE.site, super::ENTITY_TO_SCRIPT_HANDLE, VEHICLE_FROM_ID, PED_COMPONENT_71, super::PED_COMPONENT_51],
            Ask::ExplosionAhead => &[ADD_EXPLOSION.site],
            Ask::PopHeads => &[EXPLODE_PED_HEAD.site, super::ENTITY_TO_SCRIPT_HANDLE],
            Ask::HandsUp => &[TASK_HANDS_UP.site, super::ENTITY_TO_SCRIPT_HANDLE],
            Ask::Cower => &[TASK_COWER.site, super::ENTITY_TO_SCRIPT_HANDLE],
            Ask::CarMine => &[
                SET_VEHICLE_IS_STOLEN.site, SET_VEHICLE_HAS_BEEN_OWNED_BY_PLAYER.site, SET_VEHICLE_INFLUENCES_WANTED_LEVEL.site,
                SET_VEHICLE_DOORS_LOCKED.site, super::ENTITY_TO_SCRIPT_HANDLE, VEHICLE_FROM_ID, PED_COMPONENT_71, super::PED_COMPONENT_51,
            ],
            Ask::UnlockCars => &[SET_VEHICLE_DOORS_LOCKED.site, super::ENTITY_TO_SCRIPT_HANDLE],
            Ask::PutOutFires => &[STOP_FIRE_IN_RANGE.site],
            Ask::CallOffPolice => &[CANCEL_ALL_POLICE_REPORTS.site],
            Ask::DryOff => &[SET_PED_WETNESS_AMOUNT.site, super::ENTITY_TO_SCRIPT_HANDLE],
            Ask::ProbeScripts => &[DOES_SCRIPT_WITH_NAME_HASH_EXIST.site],
            Ask::AddAmount { .. } | Ask::CreateItem { .. } | Ask::AddToId { .. } => &[super::INVENTORY_GET, INV_APPLY_RECORD],
            Ask::ListInventory | Ask::ListListeners => &[super::INVENTORY_GET],
            Ask::Capacity { .. } => &[super::INVENTORY_GET],
            Ask::AddMoney(_) => &[super::INVENTORY_GET, INV_APPLY_RECORD],
            Ask::LaunchPeople => &[SET_POSITION_SLOT],
            Ask::ClearArea => &[VEHICLE_DELETE, PED_DELETE, PED_CAN_BE_DELETED, ENTITY_SCRIPT_OWNER, VEHICLE_NONRANDOM_OCCUPANT, VEHICLE_FROM_ID, PED_COMPONENT_71, super::PED_COMPONENT_51],
        }
    }
}

/// A switch of this part of the trainer (not kept for the next start: noclip or a stopped clock in the
/// first second of a game would surprise).
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Toggle {
    Noclip,
    FreezeClock,
    CarNoDamage,
    NoRagdoll,
    Invisible,
    InfiniteBreath,
    TyresProof,
    AutoRepair,
    SuperJump,
    FastCar,
    StrongCar,
    CleanCar,
    Drunk,
    NoGravity,
    Ignored,
    PeopleFlee,
    FastHeal,
    BikeGrip,
    Ghost,
    Unflinching,
    NakedMe,
    NakedWorld,
    NeutralPedsFlee,
    FlyingCar,
}

impl Toggle {
    pub const ALL: [Toggle; 24] = [
        Toggle::Noclip,
        Toggle::FreezeClock,
        Toggle::CarNoDamage,
        Toggle::NoRagdoll,
        Toggle::Invisible,
        Toggle::InfiniteBreath,
        Toggle::TyresProof,
        Toggle::AutoRepair,
        Toggle::SuperJump,
        Toggle::FastCar,
        Toggle::StrongCar,
        Toggle::CleanCar,
        Toggle::Drunk,
        Toggle::NoGravity,
        Toggle::Ignored,
        Toggle::PeopleFlee,
        Toggle::FastHeal,
        Toggle::BikeGrip,
        Toggle::Ghost,
        Toggle::Unflinching,
        Toggle::NakedMe,
        Toggle::NakedWorld,
        Toggle::NeutralPedsFlee,
        Toggle::FlyingCar,
    ];

    pub fn label(self) -> &'static str {
        match self {
            Toggle::Noclip => "NOCLIP (WASD, SPACE/CTRL, SHIFT/ALT)",
            Toggle::FreezeClock => "FREEZE TIME",
            Toggle::CarNoDamage => "VEHICLE TAKES NO DAMAGE",
            Toggle::NoRagdoll => "NEVER FALL OVER",
            Toggle::Invisible => "INVISIBLE",
            Toggle::InfiniteBreath => "BREATHE UNDER WATER",
            Toggle::TyresProof => "BULLETPROOF TYRES",
            Toggle::AutoRepair => "CAR REPAIRS ITSELF",
            Toggle::SuperJump => "SUPER JUMP",
            Toggle::FastCar => "FASTER CAR",
            Toggle::StrongCar => "UNBREAKABLE CAR (NO DENTS)",
            Toggle::CleanCar => "CAR ALWAYS CLEAN",
            Toggle::Drunk => "DRUNK",
            Toggle::NoGravity => "NO GRAVITY",
            Toggle::Ignored => "EVERYONE IGNORES YOU",
            Toggle::PeopleFlee => "PEOPLE RUN FROM YOU",
            Toggle::FastHeal => "HEAL FAST",
            Toggle::BikeGrip => "NEVER FALL OFF BIKES (NO WINDSCREEN)",
            Toggle::Ghost => "GHOST (SEE-THROUGH)",
            Toggle::Unflinching => "SHRUG OFF HITS (NO FLINCHING)",
            Toggle::NakedMe => "18+ NAKED (ADULTS ONLY)",
            Toggle::NakedWorld => "18+ EVERYONE NAKED (ADULTS ONLY)",
            Toggle::NeutralPedsFlee => "NEUTRAL PEDS FLEE",
            Toggle::FlyingCar => "FLYING CARS (HOLD SPACE AT 58 KM/H)",
        }
    }

    fn needs(self) -> &'static [Site] {
        match self {
            Toggle::Noclip => &[SET_POSITION_SLOT, GROUND_Z, VEHICLE_FROM_ID, PED_COMPONENT_71, super::PED_COMPONENT_51],
            Toggle::FreezeClock => &[CLOCK_IS_PAUSED],
            Toggle::CarNoDamage => &[HEALTH_COMPONENT_CREATE, VEHICLE_FROM_ID, PED_COMPONENT_71, super::PED_COMPONENT_51],
            Toggle::NoRagdoll => &[SET_PED_CAN_RAGDOLL.site, super::ENTITY_TO_SCRIPT_HANDLE],
            Toggle::Invisible => &[SET_ENTITY_VISIBLE.site, super::ENTITY_TO_SCRIPT_HANDLE],
            Toggle::InfiniteBreath => &[SET_PED_MAX_TIME_UNDERWATER.site, super::ENTITY_TO_SCRIPT_HANDLE],
            Toggle::TyresProof => &[SET_VEHICLE_TYRES_CAN_BURST.site, super::ENTITY_TO_SCRIPT_HANDLE, VEHICLE_FROM_ID, PED_COMPONENT_71, super::PED_COMPONENT_51],
            Toggle::AutoRepair => &[SET_VEHICLE_FIXED.site, super::ENTITY_TO_SCRIPT_HANDLE, VEHICLE_FROM_ID, PED_COMPONENT_71, super::PED_COMPONENT_51],
            Toggle::SuperJump => &[IS_PED_JUMPING.site, SET_ENTITY_VELOCITY.site, super::ENTITY_TO_SCRIPT_HANDLE],
            Toggle::FastCar => &[MODIFY_VEHICLE_TOP_SPEED.site, super::ENTITY_TO_SCRIPT_HANDLE, VEHICLE_FROM_ID, PED_COMPONENT_71, super::PED_COMPONENT_51],
            Toggle::StrongCar => &[
                SET_ENTITY_INVINCIBLE.site, SET_VEHICLE_CAN_BE_VISIBLY_DAMAGED.site, SET_VEHICLE_STRONG.site, SET_VEHICLE_WHEELS_CAN_BREAK.site,
                super::ENTITY_TO_SCRIPT_HANDLE, VEHICLE_FROM_ID, PED_COMPONENT_71, super::PED_COMPONENT_51,
            ],
            Toggle::CleanCar => &[SET_VEHICLE_DIRT_LEVEL.site, SET_VEHICLE_MUD_LEVEL.site, super::ENTITY_TO_SCRIPT_HANDLE, VEHICLE_FROM_ID, PED_COMPONENT_71, super::PED_COMPONENT_51],
            Toggle::Drunk => &[SET_PED_DRUNKNESS.site, super::ENTITY_TO_SCRIPT_HANDLE],
            Toggle::NoGravity => &[SET_PED_GRAVITY.site, super::ENTITY_TO_SCRIPT_HANDLE],
            Toggle::Ignored => &[SET_EVERYONE_IGNORE_PLAYER.site, super::ENTITY_TO_SCRIPT_HANDLE],
            Toggle::PeopleFlee => &[SET_ALL_RANDOM_PEDS_FLEE_THIS_FRAME.site, super::ENTITY_TO_SCRIPT_HANDLE],
            Toggle::FastHeal => &[SET_PLAYER_HEALTH_RECHARGE_MULTIPLIER.site, super::ENTITY_TO_SCRIPT_HANDLE],
            Toggle::BikeGrip => &[SET_PED_CAN_BE_KNOCKED_OFF_VEHICLE.site, SET_PED_CONFIG_FLAG.site, super::ENTITY_TO_SCRIPT_HANDLE],
            Toggle::Ghost => &[SET_ENTITY_ALPHA.site, RESET_ENTITY_ALPHA.site, super::ENTITY_TO_SCRIPT_HANDLE],
            Toggle::Unflinching => &[SET_PED_CONFIG_FLAG.site, super::ENTITY_TO_SCRIPT_HANDLE],
            Toggle::NakedMe | Toggle::NakedWorld => naked::NEEDS,
            Toggle::FlyingCar => &[super::ENTITY_TO_SCRIPT_HANDLE, GET_GAMEPLAY_CAM_ROT.site, GET_ENTITY_SPEED.site, SET_ENTITY_VELOCITY.site, VEHICLE_FROM_ID, PED_COMPONENT_71, super::PED_COMPONENT_51],
            Toggle::NeutralPedsFlee => &[SET_ALL_NEUTRAL_RANDOM_PEDS_FLEE_THIS_FRAME.site, super::ENTITY_TO_SCRIPT_HANDLE],
        }
    }
}

static TOGGLES: [AtomicBool; Toggle::ALL.len()] = [const { AtomicBool::new(false) }; Toggle::ALL.len()];
/// The ped config flags Open Menyoo sets to keep the player on a bike or in a car through a crash, each with the
/// value it takes when on (the opposite when off): 3, 90, 125, 1107 on; 21 and 37 off.
const BIKE_GRIP_FLAGS: &[(u64, bool)] = &[(3, true), (21, false), (37, false), (90, true), (125, true), (1107, true)];
/// The ped config flags Open Menyoo sets so hits, bullets and blasts never make the player flinch or stagger.
const NO_FLINCH_FLAGS: &[(u64, bool)] = &[
    (26, true), (47, true), (59, true), (198, false), (209, true), (210, true), (227, true), (242, true), (272, true), (273, true),
    (310, false), (317, true),
];

/// Wind speeds the menu steps through, in m/s; before the first, the game's own weather decides.
const WIND_STEPS: [f32; 6] = [0.0, 5.0, 10.0, 20.0, 30.0, 40.0];
/// The wind asked for, as f32 bits; u32::MAX: the game's own.
static WIND_NOW: AtomicU32 = AtomicU32::new(u32::MAX);
static WIND_SENT: std::sync::atomic::AtomicU64 = std::sync::atomic::AtomicU64::new(0);

/// The wind step after `now` (`by` 1) or before it (-1): None is the game's own wind.
pub fn wind_step(now: Option<f32>, by: isize) -> Option<f32> {
    let i = now.map_or(-1, |w| WIND_STEPS.iter().position(|&s| s >= w - 0.001).unwrap_or(WIND_STEPS.len() - 1) as isize);
    let next = (i + by).clamp(-1, WIND_STEPS.len() as isize - 1);
    usize::try_from(next).ok().map(|n| WIND_STEPS[n])
}

pub fn wind() -> Option<f32> {
    let bits = WIND_NOW.load(Ordering::Relaxed);
    (bits != u32::MAX).then(|| f32::from_bits(bits))
}

pub fn step_wind(by: isize) {
    WIND_NOW.store(wind_step(wind(), by).map_or(u32::MAX, f32::to_bits), Ordering::Relaxed);
    WIND_SENT.store(0, Ordering::Relaxed);
}

pub fn wind_available() -> bool {
    works(&[SET_WIND_SPEED.site])
}

/// Once a second while a wind is asked for: the weather would otherwise bring its own back.
fn apply_wind(now: u64) {
    let Some(w) = wind() else { return };
    if !wind_available() || now < WIND_SENT.load(Ordering::Relaxed) {
        return;
    }
    WIND_SENT.store(now + 1000, Ordering::Relaxed);
    call(SET_WIND_SPEED, &mut [fcell(w)]);
}

/// The camera's horizontal heading from its rotation in degrees (pitch, roll, yaw).
fn cam_dir(rot: [f32; 3]) -> [f32; 3] {
    let y = rot[2].to_radians();
    [-y.sin(), y.cos(), 0.0]
}

fn noclip_speed(shift: bool, precision: bool) -> f32 {
    if precision { NOCLIP_PRECISION_SPEED } else { NOCLIP_SPEED[usize::from(shift)] }
}

/// Noclip's level direction for W, A, S and D from the camera heading. Vertical controls are independent.
/// Diagonals keep the same speed as straight movement.
fn fly_step(dir: [f32; 3], w: bool, a: bool, s: bool, d: bool) -> [f32; 3] {
    let along = f32::from(u8::from(w)) - f32::from(u8::from(s));
    let side = f32::from(u8::from(d)) - f32::from(u8::from(a));
    let len = (dir[0] * dir[0] + dir[1] * dir[1]).sqrt();
    let right = if len > 1e-4 { [dir[1] / len, -dir[0] / len] } else { [1.0, 0.0] };
    unit_vector([dir[0] * along + right[0] * side, dir[1] * along + right[1] * side, dir[2] * along])
}

/// The player or vehicle's move direction, using the camera when it is available and the entity's facing otherwise.
fn noclip_step(
    camera: Option<[f32; 3]>,
    facing: [f32; 3],
    w: bool,
    a: bool,
    s: bool,
    d: bool,
    up: bool,
    down: bool,
) -> [f32; 3] {
    let dir = camera.unwrap_or([facing[0], facing[1], 0.0]);
    let mut step = fly_step(dir, w, a, s, d);
    step[2] += f32::from(u8::from(up)) - f32::from(u8::from(down));
    unit_vector(step)
}

fn unit_vector(v: [f32; 3]) -> [f32; 3] {
    let len = (v[0] * v[0] + v[1] * v[1] + v[2] * v[2]).sqrt();
    if len > 1.0 { [v[0] / len, v[1] / len, v[2] / len] } else { v }
}

/// Where the gameplay camera looks, when the native matches this build.
fn camera_dir() -> Option<[f32; 3]> {
    if !works(&[GET_GAMEPLAY_CAM_ROT.site]) {
        return None;
    }
    let r = call_ret(GET_GAMEPLAY_CAM_ROT, &mut [2], 2);
    let rot = [f32::from_bits(r[0] as u32), f32::from_bits((r[0] >> 32) as u32), f32::from_bits(r[1] as u32)];
    rot.iter().all(|v| v.is_finite()).then(|| cam_dir(rot))
}

/// The explosion kind `Ask::ExplosionAhead` asks for (the watch file's `explosiontype`). Kind 0 makes nothing in
/// this game; 1 is a fireball (seen 2 Dec 2026), 2 to 4 smoke and fire.
static EXPLOSION_KIND: AtomicU32 = AtomicU32::new(1);

pub fn set_explosion_kind(kind: u32) {
    EXPLOSION_KIND.store(kind, Ordering::Relaxed);
}

/// Script names `Ask::ProbeScripts` asks the game about.
static PROBE: Mutex<Vec<String>> = Mutex::new(Vec::new());

pub fn probe_scripts(names: &[&str]) {
    if let Ok(mut p) = PROBE.lock() {
        p.extend(names.iter().map(|n| n.to_lowercase()));
    }
}

/// The game's name hash (Jenkins one-at-a-time, lower case).
fn joaat(s: &str) -> u32 {
    let mut h: u32 = 0;
    for b in s.bytes() {
        h = h.wrapping_add(u32::from(b.to_ascii_lowercase()));
        h = h.wrapping_add(h << 10);
        h ^= h >> 6;
    }
    h = h.wrapping_add(h << 3);
    h ^= h >> 11;
    h.wrapping_add(h << 15)
}
/// The new switches as last applied (a bit per `Toggle`), so turning one off is applied once.
static APPLIED: AtomicU32 = AtomicU32::new(0);
/// Whether the player was jumping at the last frame (`Toggle::SuperJump`).
static JUMPING: AtomicBool = AtomicBool::new(false);
/// How far ahead `Ask::ExplosionAhead` goes off, as `f32` bits (12 m).
static EXPLOSION_AHEAD: AtomicU32 = AtomicU32::new(0x4140_0000);

pub fn set_explosion_distance(metres: f32) {
    EXPLOSION_AHEAD.store(metres.to_bits(), Ordering::Relaxed);
}
/// The slow-motion step ([`SLOW_SCALES`]).
static SLOW: AtomicU32 = AtomicU32::new(0);
/// The clock's hour as last seen, `u32::MAX` while unknown.
static HOUR: AtomicU32 = AtomicU32::new(u32::MAX);

pub fn is_on(t: Toggle) -> bool {
    TOGGLES[t as usize].load(Ordering::Relaxed)
}

pub fn available(t: Toggle) -> bool {
    works(t.needs())
}

pub fn ask_available(a: Ask) -> bool {
    works(a.needs())
}

pub fn set(t: Toggle, on: bool) {
    TOGGLES[t as usize].store(on, Ordering::Relaxed);
}

pub fn slow() -> f32 {
    SLOW_SCALES[SLOW.load(Ordering::Relaxed) as usize % SLOW_SCALES.len()]
}

pub fn slow_available() -> bool {
    works(&[TIME_SCALE_SET])
}

/// The next slow-motion step (`by` 1) or the one before (-1).
pub fn step_slow(by: isize) {
    let n = SLOW_SCALES.len() as isize;
    let i = SLOW.load(Ordering::Relaxed) as isize;
    SLOW.store((((i + by) % n + n) % n) as u32, Ordering::Relaxed);
}

/// The people and traffic around, as a share of the game's own (`VICTORY_DENSITY`, 0.0 to 1.0; F8 WORLD
/// changes it): fewer of them is less work for the processor, which is what holds the frame rate.
const DENSITY_STEPS: [f32; 7] = [0.0, 0.2, 0.3, 0.5, 0.7, 0.85, 1.0];
static DENSITY_NOW: std::sync::atomic::AtomicU32 = std::sync::atomic::AtomicU32::new(u32::MAX);

pub fn density() -> f32 {
    let bits = DENSITY_NOW.load(Ordering::Relaxed);
    if bits != u32::MAX {
        return f32::from_bits(bits);
    }
    let asked = std::env::var("VICTORY_DENSITY").ok().and_then(|v| v.trim().parse::<f32>().ok()).filter(|d| d.is_finite()).map_or(1.0, |d| d.clamp(0.0, 1.0));
    tracing::warn!(density = asked, "trainer: people and traffic around (VICTORY_DENSITY)");
    DENSITY_NOW.store(asked.to_bits(), Ordering::Relaxed);
    asked
}

pub fn set_density(d: f32) {
    DENSITY_NOW.store(d.clamp(0.0, 1.0).to_bits(), Ordering::Relaxed);
}

pub fn density_available() -> bool {
    works(&[AMBIENT_PED_DENSITY.site, SCENARIO_PED_DENSITY.site, VEHICLE_DENSITY.site, RANDOM_VEHICLE_DENSITY.site, PARKED_VEHICLE_DENSITY.site])
}

/// The next step of [`DENSITY_STEPS`] (`by` 1) or the one before (-1).
pub fn step_density(by: isize) {
    let now = density();
    let i = DENSITY_STEPS.iter().position(|&s| s >= now - 0.001).unwrap_or(DENSITY_STEPS.len() - 1) as isize;
    let n = DENSITY_STEPS.len() as isize;
    set_density(DENSITY_STEPS.get(((i + by).clamp(0, n - 1)) as usize).copied().unwrap_or(1.0));
}

/// Each frame, below 100%: the game's own population multipliers (missions' and story people are not ambient).
fn apply_density() {
    let d = density();
    if d >= 0.999 || !density_available() {
        return;
    }
    let cell = u64::from(d.to_bits());
    for n in DENSITY {
        call(n, &mut [cell]);
    }
}

pub fn hour() -> Option<u32> {
    let h = HOUR.load(Ordering::Relaxed);
    (h < 24).then_some(h)
}

/// Every vehicle model of the game: (model hash, "MAKE NAME"), by name; filled once the player is in the
/// world (and again while names are still loading).
pub fn vehicles() -> MutexGuard<'static, Vec<(u64, String)>> {
    lock(&VEHICLES)
}

/// Every weapon the player could hold: (name hash, name), by name.
pub fn weapons() -> MutexGuard<'static, Vec<(u32, String)>> {
    lock(&WEAPONS)
}

/// The game's weather types: (name hash, name).
pub fn weathers() -> MutexGuard<'static, Vec<(u32, String)>> {
    lock(&WEATHERS)
}

/// The weather held, if any.
pub fn held_weather() -> Option<u32> {
    lock(&STATE).weather
}

/// Saved places (`teleports.txt` in the mods folder): name and position.
pub fn places() -> MutexGuard<'static, Vec<(String, [f32; 3])>> {
    lock(&PLACES)
}

static VEHICLES: Mutex<Vec<(u64, String)>> = Mutex::new(Vec::new());
static WEAPONS: Mutex<Vec<(u32, String)>> = Mutex::new(Vec::new());
static WEATHERS: Mutex<Vec<(u32, String)>> = Mutex::new(Vec::new());
static PLACES: Mutex<Vec<(String, [f32; 3])>> = Mutex::new(Vec::new());
static PLACES_FILE: OnceLock<PathBuf> = OnceLock::new();

/// `teleports.txt`: `name | x y z` a line, `#` comments.
pub fn parse_places(text: &str) -> Vec<(String, [f32; 3])> {
    text.lines()
        .filter_map(|line| {
            let line = line.split('#').next()?.trim();
            let (name, at) = line.split_once('|')?;
            let v: Vec<f32> = at.split_whitespace().filter_map(|w| w.parse().ok()).collect();
            let name = clean(name.trim());
            (v.len() == 3 && v.iter().all(|f| f.is_finite()) && !name.is_empty()).then(|| (name, [v[0], v[1], v[2]]))
        })
        .collect()
}

/// Places every player gets at the top of GO TO PLACE (saved by edupode, 2 Dec 2026, in the game's own world):
/// not written to anyone's `teleports.txt`.
pub const BUILT_IN_PLACES: [(&str, [f32; 3]); 3] = [
    ("HOME MAILBOX (CASH)", [-2325.37, -5550.42, 2.94]),
    ("HOME SAFE (CASH)", [-2352.34, -5533.29, 7.00]),
    ("PRODUCT STASH", [-1841.14, -2886.64, 4.97]),
];

fn built_in(name: &str, at: [f32; 3]) -> bool {
    BUILT_IN_PLACES.iter().any(|(n, p)| *n == name && p.iter().zip(at).all(|(a, b)| (a - b).abs() < 0.01))
}

pub(super) fn load_places(dir: &std::path::Path) {
    let path = dir.join("teleports.txt");
    let mut all: Vec<(String, [f32; 3])> = BUILT_IN_PLACES.iter().map(|(n, p)| ((*n).to_owned(), *p)).collect();
    all.extend(parse_places(&std::fs::read_to_string(&path).unwrap_or_default()).into_iter().filter(|(n, p)| !built_in(n, *p)));
    *lock(&PLACES) = all;
    let _ = PLACES_FILE.set(path);
}

fn save_places() {
    let Some(path) = PLACES_FILE.get() else { return };
    let mut text = String::from("# Teleports for F8 (TELEPORT > GO TO PLACE): name | x y z, one a line.\n");
    for (name, [x, y, z]) in lock(&PLACES).iter().filter(|(n, p)| !built_in(n, *p)) {
        text.push_str(&format!("{name} | {x:.2} {y:.2} {z:.2}\n"));
    }
    if let Err(e) = std::fs::write(path, text) {
        tracing::warn!(path = %path.display(), %e, "trainer: places not saved");
    }
}

/// A name the menu's letters can draw: capitals, digits and a few signs.
pub fn clean(s: &str) -> String {
    let mut out = String::new();
    for c in s.chars() {
        let c = c.to_ascii_uppercase();
        if c == ' ' {
            if !out.ends_with(' ') {
                out.push(' ');
            }
        } else if c.is_ascii_alphanumeric() || "-.+/:()!".contains(c) {
            out.push(c);
        } else if c == '\'' || c == '`' {
            // (The menu's font has no apostrophe: it drew a block.)
        } else if !out.ends_with(' ') {
            out.push(' ');
        }
    }
    out.trim().to_owned()
}

// --- Reading the game -------------------------------------------------------------------------------

#[repr(C, align(16))]
struct F4([f32; 4]);

#[repr(C, align(16))]
struct Block<const N: usize>([u8; N]);

impl<const N: usize> Block<N> {
    fn new() -> Self {
        Self([0; N])
    }
    fn put(&mut self, at: usize, v: &[u8]) {
        self.0[at..at + v.len()].copy_from_slice(v);
    }
    fn ptr(&mut self) -> *mut u8 {
        self.0.as_mut_ptr()
    }
}

fn rd_u8(at: usize) -> Option<u8> {
    let mut b = [0u8; 1];
    cheats::read(at, &mut b).then_some(b[0])
}

fn rd_u16(at: usize) -> Option<u16> {
    let mut b = [0u8; 2];
    cheats::read(at, &mut b).then(|| u16::from_le_bytes(b))
}

fn rd_bytes(at: usize, n: usize) -> Option<Vec<u8>> {
    let mut b = vec![0u8; n];
    cheats::read(at, &mut b).then_some(b)
}

fn u32_at(b: &[u8], at: usize) -> u32 {
    u32::from_le_bytes([b[at], b[at + 1], b[at + 2], b[at + 3]])
}

fn u64_at(b: &[u8], at: usize) -> u64 {
    u64::from_le_bytes(b[at..at + 8].try_into().unwrap_or([0; 8]))
}

fn plausible(p: usize) -> bool {
    (0x1_0000..0x7FFF_FFFF_0000).contains(&p) && p & 7 == 0
}

/// World position of an entity (32 m cells on x and y).
fn position(ent: usize) -> Option<[f32; 3]> {
    let b = rd_bytes(ent + POSITION, 16)?;
    let f = |i: usize| f32::from_le_bytes([b[i], b[i + 1], b[i + 2], b[i + 3]]);
    let cell = |i: usize| f32::from(i16::from_le_bytes([b[i], b[i + 1]]));
    Some([f(0) + 32.0 * cell(12), f(4) + 32.0 * cell(14), f(8)]).filter(|v| v.iter().all(|x| x.is_finite()))
}

fn forward(ent: usize) -> Option<[f32; 3]> {
    Some([rd_f32(ent + FORWARD)?, rd_f32(ent + FORWARD + 4)?, rd_f32(ent + FORWARD + 8)?]).filter(|v| v.iter().all(|x| x.is_finite()))
}

fn heading(ent: usize) -> f32 {
    forward(ent).map_or(0.0, |f| (-f[0]).atan2(f[1]))
}

/// Moves a ped or vehicle at once, through its own `SetPosition` (warp: no transition).
fn set_position(ent: usize, p: [f32; 3]) -> bool {
    let Some(vt) = rd_u64(ent).map(|v| v as usize).filter(|&v| plausible(v)) else { return false };
    let Some(f) = rd_u64(vt + VT_SET_POSITION).map(|v| v as usize).filter(|&f| f != 0) else { return false };
    // SAFETY: the slot of a live entity's class; checked against VIper's map for the ped class at install.
    let f: extern "C" fn(usize, *const F4, u8, u8, u8) = unsafe { std::mem::transmute(f) };
    f(ent, &F4([p[0], p[1], p[2], 0.0]), 1, 1, 1);
    true
}

fn model_of(ent: usize) -> u64 {
    rd_u64(ent + ARCHETYPE).filter(|&a| a != 0).and_then(|a| rd_u64(a as usize + MODEL_HASH)).unwrap_or(0)
}

/// Every live object of an entity pool (peds, vehicles, vehicle models).
fn live(global: u32) -> Vec<usize> {
    let Some(pool) = rd_u64(base() + global as usize).map(|p| p as usize).filter(|&p| p != 0) else { return Vec::new() };
    let (Some(storage), Some(stride), Some(cap), Some(flags), Some(mask)) = (
        rd_u64(pool + super::POOL_STORAGE),
        rd_u32(pool + super::POOL_STRIDE),
        rd_u32(pool + super::POOL_CAPACITY),
        rd_u64(pool + super::POOL_FLAGS),
        rd_u32(pool + super::POOL_LIVE_MASK),
    ) else {
        return Vec::new();
    };
    let cap = (cap as usize).min(8192);
    if storage == 0 || stride == 0 || flags == 0 {
        return Vec::new();
    }
    let Some(f) = rd_bytes(flags as usize, 4 * cap) else { return Vec::new() };
    (0..cap).filter(|&i| mask & !u32_at(&f, 4 * i) == 0).map(|i| storage as usize + stride as usize * i).collect()
}

/// The vehicle the ped is in, if any (VIper's `ped_vehicle`).
fn ped_vehicle(ped: usize) -> Option<usize> {
    let id = entity_id(ped);
    let c = game!(super::PED_COMPONENT_51, fn(u32) -> usize)(id);
    if c != 0
        && let Some(info) = rd_u64(c + PED_VEHICLE_INFO).map(|i| i as usize).filter(|&i| i != 0)
        && rd_u8(info + 180).is_some_and(|f| f & 2 != 0)
        && let Some(vid) = rd_u32(info + 248)
    {
        let v = game!(VEHICLE_FROM_ID, fn(u32) -> usize)(vid);
        if v != 0 {
            return Some(v);
        }
    }
    let vc = game!(PED_COMPONENT_71, fn(u32) -> usize)(id);
    if vc != 0 && rd_u32(vc + 16).is_some_and(|f| f & 0x20 != 0) {
        let v = rd_u64(vc + 2200).unwrap_or(0) as usize & !0xF;
        if v != 0 && live(VEHICLE_POOL).contains(&v) {
            return Some(v);
        }
    }
    None
}

/// The text of a label in the player's language.
fn text(label: u32) -> Option<String> {
    let p = game!(TEXT_GET_STRING, fn(u32, u8) -> usize)(label, 1);
    if p == 0 {
        return None;
    }
    let mut b = [0u8; 96];
    // A string near the end of its block: read less.
    let n = [96usize, 48, 24, 12].into_iter().find(|&n| cheats::read(p, &mut b[..n]))?;
    let end = b[..n].iter().position(|&c| c == 0).unwrap_or(n);
    let s = clean(&String::from_utf8_lossy(&b[..end]));
    (!s.is_empty()).then_some(s)
}

fn build_vehicles() -> Vec<(u64, String)> {
    let mut out: Vec<(u64, String)> = Vec::new();
    for mi in live(VEHICLE_MODEL_POOL) {
        let Some(b) = rd_bytes(mi, 0x120) else { continue };
        if b[MODEL_TYPE] & 7 != TYPE_VEHICLE {
            continue;
        }
        let hash = u64_at(&b, MODEL_HASH);
        let (name, make) = (text(u32_at(&b, 0x118)), text(u32_at(&b, 0x11C)));
        let label = match (make, name) {
            (Some(m), Some(n)) if !n.starts_with(&m) => format!("{m} {n}"),
            (_, Some(n)) => n,
            (Some(m), None) => format!("{m} {hash:016X}"),
            (None, None) => format!("MODEL {hash:016X}"),
        };
        if hash != 0 && !out.iter().any(|(h, _)| *h == hash) {
            out.push((hash, label));
        }
    }
    out.sort_by(|a, b| (a.1.starts_with("MODEL "), &a.1).cmp(&(b.1.starts_with("MODEL "), &b.1)));
    out
}

fn build_weapons() -> Vec<(u32, String)> {
    let Some(registry) = rd_u64(base() + ITEMDEF_REGISTRY as usize).map(|r| r as usize).filter(|&r| r != 0) else { return Vec::new() };
    let (Some(entries), Some(count)) = (rd_u64(registry + 0x58), rd_bytes(registry + 0x60, 2)) else { return Vec::new() };
    let count = usize::from(u16::from_le_bytes([count[0], count[1]]));
    if entries == 0 {
        return Vec::new();
    }
    let Some(all) = rd_bytes(entries as usize, 104 * count) else { return Vec::new() };
    let mut out = Vec::new();
    for i in 0..count {
        let rec = 104 * i + 8;
        if u32_at(&all, rec + 0x10) != ITEM_TYPE_WEAPON {
            continue;
        }
        let hash = u32_at(&all, rec + 0x08);
        if HIDDEN_WEAPONS.contains(&hash) || game!(WEAPON_INFO_FIND, fn(u32) -> usize)(hash) == 0 {
            continue;
        }
        let mut label = hash;
        game!(ITEMDEF_NAME_LABEL, fn(u32, *mut u32, u8) -> u8)(hash, &mut label, 0);
        if let Some(name) = text(label).filter(|n| !NOT_WEAPONS.contains(&n.as_str())) {
            out.push((hash, name));
        }
    }
    out.sort_by(|a, b| a.1.cmp(&b.1));
    // One of each name (the game has three claw hammers and five golf clubs).
    out.dedup_by(|a, b| a.1 == b.1);
    out
}

fn build_weathers() -> Vec<(u32, String)> {
    let (Some(count), Some(types)) = (rd_u32(base() + WEATHER_COUNT as usize), rd_u64(base() + WEATHER_TYPES as usize)) else { return Vec::new() };
    // (Read before the weather is set up, the count was 64 or more of nothing: the game has 15.)
    if types == 0 || !(1..=32).contains(&count) {
        return Vec::new();
    }
    (0..count as usize)
        .filter_map(|i| rd_u32(types as usize + 56 * i))
        .map(|h| (h, WEATHER_NAMES.iter().find(|(n, _)| *n == h).map_or_else(|| format!("WEATHER {h:08X}"), |(_, s)| (*s).to_owned())))
        .collect()
}

// --- The player's inventory (VIper's `engine.rs`) -------------------------------------------------

fn inventory(ped: usize) -> usize {
    game!(super::INVENTORY_GET, fn(u32) -> usize)(entity_id(ped))
}

/// The inventory item of a weapon, or 0.
fn find_item(inv: usize, hash: u32) -> usize {
    if let Some(c) = rd_u64(inv + 0x10).map(|c| c as usize).filter(|&c| plausible(c))
        && let (Some(n), Some(groups)) = (rd_u32(c + 0x60), rd_u64(c + 0x68))
        && (1..=4096).contains(&n)
        && plausible(groups as usize)
    {
        for gi in 0..n as usize {
            let Some(g) = rd_bytes(groups as usize + gi * 400, 400) else { continue };
            for j in 0..16 {
                if g[j] >= 0x80 {
                    continue;
                }
                let item = u64_at(&g, 16 + j * 24 + 16) as usize;
                if plausible(item)
                    && let Some(def) = rd_u64(item + 0x38).map(|d| d as usize).filter(|&d| plausible(d))
                    && rd_u32(def + 0x08) == Some(hash)
                {
                    return item;
                }
            }
        }
        return 0;
    }
    let (mut slot, mut mode) = (-1i32, -1i32);
    game!(INV_FIND_ITEM_BY_DEF, fn(usize, *const u32, *mut i32, *mut i32) -> usize)(inv + super::INVENTORY_QUERY, &hash, &mut slot, &mut mode)
}

/// Every item of the inventory whose definition has `hash` (the map's groups, as [`find_item`] reads them).
fn items_with(inv: usize, hash: u32) -> Vec<usize> {
    let mut out = Vec::new();
    let Some(c) = rd_u64(inv + 0x10).map(|c| c as usize).filter(|&c| plausible(c)) else { return out };
    let (Some(n), Some(groups)) = (rd_u32(c + 0x60), rd_u64(c + 0x68)) else { return out };
    if !(1..=4096).contains(&n) || !plausible(groups as usize) {
        return out;
    }
    for gi in 0..n as usize {
        let Some(g) = rd_bytes(groups as usize + gi * 400, 400) else { continue };
        for j in 0..16 {
            if g[j] >= 0x80 {
                continue;
            }
            let item = u64_at(&g, 16 + j * 24 + 16) as usize;
            if plausible(item)
                && let Some(def) = rd_u64(item + 0x38).map(|d| d as usize).filter(|&d| plausible(d))
                && rd_u32(def + 0x08) == Some(hash)
            {
                out.push(item);
            }
        }
    }
    out
}

/// The watch file's `trainer items <hash>`: each item of the player's inventory with that definition, its first
/// 0xA0 bytes as hex (to find how an amount is kept: money is the item currency_cash, 0x7C407083).
pub(super) fn dump_items(hash: u32) -> String {
    let ped = rd_u64(base() + super::LOCAL_PLAYER_PED as usize).unwrap_or(0) as usize;
    if ped == 0 {
        return "no player".to_owned();
    }
    let inv = inventory(ped);
    let mut out = format!("inventory {inv:#x}:");
    for item in items_with(inv, hash) {
        let hex: String = rd_bytes(item, 0xA0).map_or_else(String::new, |b| b.iter().map(|x| format!("{x:02x}")).collect());
        out.push_str(&format!(" [{item:#x} {hex}]"));
    }
    out
}

/// The watch file's `trainer itemcontainers <hash>`: for each item of the player's inventory with that definition,
/// its container object (item+0x30), 0x100 bytes as hex.
pub(super) fn dump_item_containers(hash: u32) -> String {
    let ped = rd_u64(base() + super::LOCAL_PLAYER_PED as usize).unwrap_or(0) as usize;
    if ped == 0 {
        return "no player".to_owned();
    }
    let mut out = String::new();
    for item in items_with(inventory(ped), hash) {
        let Some(c) = rd_u64(item + 0x30).map(|c| c as usize).filter(|&c| plausible(c)) else { continue };
        let hex: String = rd_bytes(c, 0x100).map_or_else(String::new, |b| b.iter().map(|x| format!("{x:02x}")).collect());
        out.push_str(&format!(" [{item:#x} -> {c:#x} {hex}]"));
    }
    out
}

/// The watch file's `trainer watchitem <hash>`: the amount (+0x18) of each item of the player's inventory with that
/// definition watched for writes (up to four), so the log names what the game runs when the amount changes.
pub(super) fn watch_items(hash: u32) -> String {
    watch_items_on(hash, crate::cheatwatch::On::Write)
}

/// As [`watch_items`], reads too (`trainer watchitemread <hash>`: what reads the money when the HUD refreshes).
pub(super) fn watch_items_on(hash: u32, on: crate::cheatwatch::On) -> String {
    let ped = rd_u64(base() + super::LOCAL_PLAYER_PED as usize).unwrap_or(0) as usize;
    if ped == 0 {
        return "no player".to_owned();
    }
    let items = items_with(inventory(ped), hash);
    let places: Vec<(usize, usize)> = items.iter().take(4).map(|&i| (i + 0x18, 4)).collect();
    if places.is_empty() {
        return "no such item".to_owned();
    }
    crate::cheatwatch::watch(&places, on);
    let amounts: Vec<String> = items.iter().take(4).map(|&i| format!("{:#x}={}", i + 0x18, rd_u32(i + 0x18).unwrap_or(0))).collect();
    format!("watching {}", amounts.join(" "))
}

/// The record the mailbox's pickup gives [`INV_APPLY_RECORD`] for its money (2 Dec 2026), for an item already
/// held: its id, its container's id, the new amount, the definition, and the same fields as they were.
fn update_record(item: usize, amount: i64) -> Option<Block<0xE0>> {
    let container = rd_u64(item + 0x30).map(|c| c as usize).filter(|&c| plausible(c))?;
    let def = rd_u64(item + 0x38).map(|d| d as usize).filter(|&d| plausible(d))?;
    let (id0, id1) = (rd_u64(item + 0x20)?, rd_u64(item + 0x28)?);
    let (c0, c1) = (rd_u64(container + 0x20)?, rd_u64(container + 0x28)?);
    let (hash, slot) = (rd_u32(def + 0x08)?, rd_u32(item + 0x40)?);
    let old = rd_u64(item + 0x18)?;
    let mut r = Block::<0xE0>::new();
    for (half, qty) in [(0usize, amount as u64), (0x68, old)] {
        r.put(half, &id0.to_le_bytes());
        r.put(half + 0x08, &id1.to_le_bytes());
        r.put(half + 0x10, &c0.to_le_bytes());
        r.put(half + 0x18, &c1.to_le_bytes());
        r.put(half + 0x20, &qty.to_le_bytes());
        r.put(half + 0x28, &0x3A_FFF4_417Fu64.to_le_bytes()); // "none", as the game's own records
        r.put(half + 0x30, &0xDFAD_CFB3_FFFF_FFFFu64.to_le_bytes()); // the pickup's reason
        r.put(half + 0x38, &hash.to_le_bytes());
        r.put(half + 0x3C, &slot.to_le_bytes());
        r.put(half + 0x40, &0x0200_0001_0000_0000u64.to_le_bytes()); // kept, no state change
        r.put(half + 0x60, &(def as u64).to_le_bytes());
    }
    r.put(0xD0, &0x9_0000_0001u64.to_le_bytes());
    Some(r)
}

/// `amount` more of the `n`th item of the player's inventory with definition `hash` (money: currency_cash,
/// 0x7C407083), through the game's own inventory record, so the change is announced as a pickup's is.
fn add_amount(ped: usize, hash: u32, amount: i64, n: u8) -> String {
    let inv = inventory(ped);
    let Some(map) = rd_u64(inv + 0x10).map(|m| m as usize).filter(|&m| inv != 0 && plausible(m)) else {
        return "no inventory".to_owned();
    };
    let items = items_with(inv, hash);
    let Some(&item) = items.get(usize::from(n)) else {
        return format!("item {hash:08X}: {} held, none at {n}", items.len());
    };
    apply_amount(map, inv, item, amount, 0)
}

/// `amount` more of the inventory item whose id ends in `id`.
fn add_to_id(ped: usize, id: u64, amount: i64, key: u32) -> String {
    let inv = inventory(ped);
    let Some(map) = rd_u64(inv + 0x10).map(|m| m as usize).filter(|&m| inv != 0 && plausible(m)) else {
        return "no inventory".to_owned();
    };
    match inventory_nodes(inv).into_iter().find(|&n| rd_u64(n + 0x28) == Some(id)) {
        Some(item) => apply_amount(map, inv, item, amount, key),
        None => format!("no item {id:x}"),
    }
}

/// One item's amount changed by `amount` through [`INV_APPLY_RECORD`].
fn apply_amount(map: usize, inv: usize, item: usize, amount: i64, key: u32) -> String {
    let hash = rd_u64(item + 0x38).and_then(|d| rd_u32(d as usize + 0x08)).unwrap_or(0);
    let old = rd_u64(item + 0x18).unwrap_or(0) as i64;
    let new = old.saturating_add(amount).clamp(0, if hash == CASH { CASH_MAX as i64 } else { 999_999_999 });
    let Some(mut r) = update_record(item, new) else { return format!("item {hash:08X}: unreadable") };
    let taken = game!(INV_APPLY_RECORD, fn(usize, usize, *const u32, *mut u8) -> bool)(map, inv, &key, r.ptr());
    let now = rd_u64(item + 0x18).unwrap_or(0);
    format!("item {hash:08X} ({item:#x}, inventory {inv:#x} [{:#x}]): {old} -> {new} asked, {} (result {}), now {now}",
        rd_u64(inv).unwrap_or(0), if taken { "taken" } else { "refused" }, r.0[0x58])
}

/// Every node of the inventory's item map (items and containers alike: 0x48-byte nodes).
fn inventory_nodes(inv: usize) -> Vec<usize> {
    let mut out = Vec::new();
    let Some(c) = rd_u64(inv + 0x10).map(|c| c as usize).filter(|&c| plausible(c)) else { return out };
    let (Some(n), Some(groups)) = (rd_u32(c + 0x60), rd_u64(c + 0x68)) else { return out };
    if !(1..=4096).contains(&n) || !plausible(groups as usize) {
        return out;
    }
    for gi in 0..n as usize {
        let Some(g) = rd_bytes(groups as usize + gi * 400, 400) else { continue };
        for j in 0..16 {
            if g[j] < 0x80 {
                let node = u64_at(&g, 16 + j * 24 + 16) as usize;
                if plausible(node) {
                    out.push(node);
                }
            }
        }
    }
    out
}

/// The listeners the inventory's item map tells of each change (image+0xFC99F0 calls each one's vtable+0x20):
/// each listener and its vtable as image offsets, and the vtable's first slots.
fn list_listeners(ped: usize) -> String {
    let inv = inventory(ped);
    let Some(map) = rd_u64(inv + 0x10).map(|m| m as usize).filter(|&m| inv != 0 && plausible(m)) else {
        return "no inventory".to_owned();
    };
    let b = base();
    let n = rd_u32(map + 0x7C).unwrap_or(0).min(64) as usize;
    let list = rd_u64(map + 0x80).unwrap_or(0) as usize;
    let hex = |a: usize, n: usize| rd_bytes(a, n).map_or_else(String::new, |v| v.chunks(8).map(|c| format!("{:x}", u64_at(c, 0))).collect::<Vec<_>>().join(" "));
    let mut out = format!("map {map:#x} inventory {inv:#x} vtable {:#x} words [{}] listeners {n}:", rd_u64(inv).unwrap_or(0).wrapping_sub(b as u64), hex(inv, 0x200));
    for i in 0..n {
        let l = rd_u64(list + 8 * i).unwrap_or(0) as usize;
        let vt = rd_u64(l).unwrap_or(0) as usize;
        let slots: Vec<String> = (0..6).map(|k| format!("{:x}", (rd_u64(vt + 8 * k).unwrap_or(0) as usize).wrapping_sub(b))).collect();
        out.push_str(&format!(" [{l:#x} vt {:x}: {} words {}]", vt.wrapping_sub(b), slots.join(" "), hex(l, 0x200)));
        // Who it tells of a finished transaction (image+0xBFE010): [+0xE8] (count +0xE4) and the pairs at
        // [+0x20] (count +0x1C, 16 bytes: object, on), each through its vtable+0x40.
        let mut subs = Vec::new();
        let ne = rd_u32(l + 0xE4).unwrap_or(0).min(32) as usize;
        for k in 0..ne {
            subs.push(rd_u64(l + 0xE8 + 8 * k).unwrap_or(0) as usize);
        }
        let np = rd_u32(l + 0x1C).unwrap_or(0).min(64) as usize;
        let pairs = rd_u64(l + 0x20).unwrap_or(0) as usize;
        for k in 0..np {
            subs.push(rd_u64(pairs + 16 * k).unwrap_or(0) as usize);
        }
        for o in subs {
            let ov = rd_u64(o).unwrap_or(0) as usize;
            let at = |k: usize| (rd_u64(ov + k).unwrap_or(0) as usize).wrapping_sub(b);
            out.push_str(&format!(" <sub {o:#x} vt {:x} +40 {:x} +78 {:x} +8 {:x}>", ov.wrapping_sub(b), at(0x40), at(0x78), at(0x8)));
        }
        out.push_str(&format!(" (subs {ne}+{np})"));
    }
    out
}

/// The watch file's `trainer invlist`: each node as `address id-low container-id-low def-hash amount flags`.
fn list_inventory(ped: usize) -> String {
    let inv = inventory(ped);
    let mut out = format!("inventory {inv:#x}:");
    for node in inventory_nodes(inv) {
        let parent = rd_u64(node + 0x30).map(|p| p as usize).filter(|&p| plausible(p));
        let def = rd_u64(node + 0x38).map(|d| d as usize).filter(|&d| plausible(d));
        out.push_str(&format!(
            " [{node:#x} {:x} in {:x} def {:08x} x{} f{:x} s{:08x}]",
            rd_u64(node + 0x28).unwrap_or(0),
            parent.and_then(|p| rd_u64(p + 0x28)).unwrap_or(0),
            def.and_then(|d| rd_u32(d + 0x08)).unwrap_or(0),
            rd_u64(node + 0x18).unwrap_or(0),
            rd_u64(node + 0x10).unwrap_or(0),
            rd_u32(node + 0x40).unwrap_or(0),
        ));
    }
    out
}

/// Money: the item currency_cash.
const CASH: u32 = 0x7C40_7083;
/// The container a pickup puts a character's cash in (its definition; the same in every save, one per character).
const POCKET: u32 = 0xED7F_9A66;
/// What pocket cash has at +0x40 (the mailbox's new cash item, 2 Dec 2026).
const CASH_SLOT: u32 = 0xF824_8DC6;

/// The home stash (the HUD's house line): the container a pickup's spare cash is put away in (def of the
/// container ...05a6 in the iso-road save, 2 Dec 2026).
const STASH: u32 = 0xF03A_F3B9;
/// The most cash a pocket keeps: a save loaded back has $20,000 in a pocket given $1,000,000 (2 Dec 2026), and the
/// HUD shows the pocket's icon full at $20,000.
const POCKET_MAX: i64 = 20_000;

/// `amount` of money for the player, in the pocket (spent at once; a save keeps it while cash's limits are lifted,
/// seen 2 Dec 2026: $320,000 and $982,480 loaded back). Should the limits not be lifted, the pocket is filled up to
/// [`POCKET_MAX`] and the rest goes in the home stash. A negative amount takes from the pocket first, then from
/// the stash. The inventory has it at once; the HUD's figures follow at the next change of money the game makes,
/// or when the save is loaded.
fn add_money(ped: usize, amount: i64) -> String {
    let inv = inventory(ped);
    let Some(map) = rd_u64(inv + 0x10).map(|m| m as usize).filter(|&m| inv != 0 && plausible(m)) else {
        return "money: no inventory".to_owned();
    };
    let def_of = |n: usize| rd_u64(n + 0x38).and_then(|d| rd_u32(d as usize + 0x08));
    let nodes = inventory_nodes(inv);
    // Each character has a pocket (Jason's, Lucia's); the player's inventory keeps its character's root node at
    // +0x70 (seen 2 Dec 2026), and the player's pocket is the one under it.
    let root = rd_u64(inv + 0x70).unwrap_or(0) as usize;
    let under_root = |mut n: usize| {
        for _ in 0..8 {
            match rd_u64(n + 0x30).map(|p| p as usize).filter(|&p| plausible(p)) {
                Some(p) if p == root => return true,
                Some(p) => n = p,
                None => return false,
            }
        }
        false
    };
    let Some(&pocket) = nodes.iter().find(|&&n| def_of(n) == Some(POCKET) && under_root(n)) else {
        return format!("money: no pocket under the character's root {root:#x}");
    };
    let pocket_id = rd_u64(pocket + 0x28).unwrap_or(0);
    let stash_id = nodes.iter().find(|&&n| def_of(n) == Some(STASH)).and_then(|&n| rd_u64(n + 0x28));
    let cash_in = |box_id: u64| nodes.iter().copied().find(|&n| def_of(n) == Some(CASH) && rd_u64(n + 0x30).and_then(|p| rd_u64(p as usize + 0x28)) == Some(box_id));
    let held = |box_id: u64| cash_in(box_id).and_then(|n| rd_u64(n + 0x18)).unwrap_or(0) as i64;
    let put = |box_id: u64, delta: i64| match cash_in(box_id) {
        Some(item) => apply_amount(map, inv, item, delta, 0),
        None if delta > 0 => create_item(ped, CASH, delta, box_id, CASH_SLOT),
        None => "none there".to_owned(),
    };
    let in_pocket = held(pocket_id);
    let (to_pocket, to_stash) = match stash_id {
        _ if amount >= 0 && CASH_UNLIMITED.load(Ordering::Relaxed) => (amount, 0),
        None => (amount.max(-in_pocket), 0),
        Some(_) if amount >= 0 => {
            let p = amount.min((POCKET_MAX - in_pocket).max(0));
            (p, amount - p)
        }
        Some(_) => {
            let p = amount.max(-in_pocket);
            (p, amount - p)
        }
    };
    let mut out = format!("money {amount}:");
    if to_pocket != 0 {
        out.push_str(&format!(" pocket {to_pocket:+}: {};", put(pocket_id, to_pocket)));
    }
    if let (Some(stash), true) = (stash_id, to_stash != 0) {
        let take = if to_stash < 0 { to_stash.max(-held(stash)) } else { to_stash };
        out.push_str(&format!(" home stash {take:+}: {};", put(stash, take)));
    }
    if stash_id.is_none() && in_pocket + to_pocket > POCKET_MAX && !CASH_UNLIMITED.load(Ordering::Relaxed) {
        out.push_str(" no home stash found: a save keeps $20,000 of the pocket");
    }
    out
}

/// Where the game keeps how much of an item a container may hold (image+0x2EB6BB0, read 2 Dec 2026): the
/// inventory's own table first ([inv+0x180], groups of 0x190 by definition hash, count [inv+0x178]; each entry a
/// list of 32-byte {container id, slot, capacity at +0x18}), then the definition's ([def+0x40], 16-byte
/// {capacity, slot}, count word [def+0x48]). Cash has 20,000 in both pocket and stash early on: a save loaded
/// back keeps no more. Each place found as (address of the capacity, its value, what it is).
fn capacity_places(inv: usize, hash: u32) -> Vec<(usize, u64, String)> {
    let mut out = Vec::new();
    if let Some(def) = item_definition(hash) {
        let list = rd_u64(def + 0x40).unwrap_or(0) as usize;
        let n = usize::from(rd_u16(def + 0x48).unwrap_or(0)).min(64);
        for k in 0..n {
            let at = list + 16 * k;
            out.push((at, rd_u64(at).unwrap_or(0), format!("definition slot {:08x}", rd_u32(at + 8).unwrap_or(0))));
        }
    }
    let groups = rd_u32(inv + 0x178).unwrap_or(0).min(4096) as usize;
    let table = rd_u64(inv + 0x180).unwrap_or(0) as usize;
    for g in 0..groups {
        let Some(b) = rd_bytes(table + g * 0x190, 0x190) else { continue };
        for j in 0..16 {
            if b[j] >= 0x80 {
                continue;
            }
            let e = 16 + j * 24;
            if u32_at(&b, e) != hash {
                continue;
            }
            let list = u64_at(&b, e + 8) as usize;
            let n = usize::from(u16::from_le_bytes([b[e + 16], b[e + 17]])).min(64);
            for k in 0..n {
                let el = list + 32 * k;
                out.push((el + 0x18, rd_u64(el + 0x18).unwrap_or(0), format!("container {:x} slot {:08x}", rd_u64(el + 8).unwrap_or(0), rd_u32(el + 0x10).unwrap_or(0))));
            }
        }
    }
    out
}

/// The game's record of item definition `hash`, as image+0xB1ED80 finds it (read 2 Dec 2026): a sorted array of
/// 0x68-byte entries at [[image+0xABB75A0]+0x58] (count word +0x60), the hash first, the record from +8. Read
/// only, so it works before a save is loaded.
fn item_definition(hash: u32) -> Option<usize> {
    let reg = rd_u64(base() + 0x0ABB_75A0).map(|r| r as usize).filter(|&r| plausible(r))?;
    let arr = rd_u64(reg + 0x58).map(|a| a as usize).filter(|&a| plausible(a))?;
    let n = usize::from(rd_u16(reg + 0x60)?);
    let (mut lo, mut hi) = (0usize, n);
    while lo < hi {
        let mid = (lo + hi) / 2;
        let k = rd_u32(arr + mid * 0x68)?;
        if k < hash {
            lo = mid + 1;
        } else {
            hi = mid;
        }
    }
    (lo < n && rd_u32(arr + lo * 0x68)? == hash).then_some(arr + lo * 0x68 + 8)
}

/// The most cash one box (pocket, stash, account) holds with the limits lifted. The game adds capacities and
/// amounts in signed 32-bit numbers: with 999,999,999 each, the bank's deposit screen showed an account limit of
/// -$1,294,967,299 (three capacities, 2,999,999,997, wrapped; a player's picture, 2 Dec 2026). 24 capacities of
/// 50,000,000 stay under 2^31.
pub const CASH_MAX: u64 = 50_000_000;

/// Cash without the game's limits: a thread raises each capacity in cash's definition (20,000 in a pocket and a
/// stash early on, 5,000 to 1,500,000 elsewhere) to [`CASH_MAX`] as soon as the definition is in memory, before a
/// save is loaded (a save loaded back keeps no more than the capacity; raised after the load, 20,000 stayed:
/// 2 Dec 2026), and again whenever the game puts them back.
/// Whether cash's limits are lifted now ([`keep_cash_unlimited`]): then all the money goes in the pocket.
static CASH_UNLIMITED: std::sync::atomic::AtomicBool = std::sync::atomic::AtomicBool::new(false);

pub fn keep_cash_unlimited() {
    let _ = std::thread::Builder::new().name("trainer cash limit".into()).spawn(|| {
        let mut logged = false;
        loop {
            if let Some(def) = item_definition(CASH) {
                let list = rd_u64(def + 0x40).unwrap_or(0) as usize;
                let n = usize::from(rd_u16(def + 0x48).unwrap_or(0)).min(64);
                let mut raised = 0;
                for k in 0..n {
                    let at = list + 16 * k;
                    if let Some(v) = rd_u64(at) && v != 0 && v != CASH_MAX {
                        cheats::write(at, &CASH_MAX.to_le_bytes());
                        raised += 1;
                    }
                }
                CASH_UNLIMITED.store(n > 0, Ordering::Relaxed);
                if raised > 0 && !logged {
                    tracing::warn!(raised, "trainer: cash's limits lifted (its definition)");
                    logged = true;
                }
            }
            std::thread::sleep(std::time::Duration::from_millis(if logged { 500 } else { 2 }));
        }
    });
}

/// The watch file's `trainer caps <hash> [value]`.
fn capacity(ped: usize, hash: u32, set: Option<u64>) -> String {
    let inv = inventory(ped);
    let places = capacity_places(inv, hash);
    let mut out = format!("capacity of {hash:08x} ({} places):", places.len());
    for (at, v, what) in places {
        if let Some(n) = set {
            cheats::write(at, &n.to_le_bytes());
        }
        out.push_str(&format!(" [{what}: {v} -> {}]", rd_u64(at).unwrap_or(0)));
    }
    out
}

/// The ids this trainer gives new items: the game's own are 0x8000000000000000 and a 64-bit number; ours
/// count from a tag the game's do not start with.
static NEXT_ID: std::sync::atomic::AtomicU64 = std::sync::atomic::AtomicU64::new(0x5643_5452_0000_0000);

/// A new item of definition `hash` (`amount` of it) in the container whose id ends in `container`, made by the
/// game from a record as a pickup's new item is (the mailbox's second record, 2 Dec 2026): a definition
/// pointer of 0 lets the game look the definition up by its hash, so any item can be made.
fn create_item(ped: usize, hash: u32, amount: i64, container: u64, slot: u32) -> String {
    let inv = inventory(ped);
    let Some(map) = rd_u64(inv + 0x10).map(|m| m as usize).filter(|&m| inv != 0 && plausible(m)) else {
        return "no inventory".to_owned();
    };
    let nodes = inventory_nodes(inv);
    let Some(&box_) = nodes.iter().find(|&&n| rd_u64(n + 0x28) == Some(container)) else {
        return format!("no container {container:x}");
    };
    let (c0, c1) = (rd_u64(box_ + 0x20).unwrap_or(0), container);
    let id1 = loop {
        let id = NEXT_ID.fetch_add(1, Ordering::Relaxed);
        if !nodes.iter().any(|&n| rd_u64(n + 0x28) == Some(id)) {
            break id;
        }
    };
    let mut r = Block::<0xE0>::new();
    r.put(0x00, &0x8000_0000_0000_0000u64.to_le_bytes());
    r.put(0x08, &id1.to_le_bytes());
    r.put(0x10, &c0.to_le_bytes());
    r.put(0x18, &c1.to_le_bytes());
    r.put(0x20, &(amount.clamp(1, if hash == CASH { CASH_MAX as i64 } else { 999_999_999 }) as u64).to_le_bytes());
    r.put(0x28, &0x3A_FFF4_417Fu64.to_le_bytes());
    r.put(0x30, &0xDFAD_CFB3_FFFF_FFFFu64.to_le_bytes());
    r.put(0x38, &hash.to_le_bytes());
    r.put(0x3C, &slot.to_le_bytes());
    r.put(0x40, &0x0100_0001_5643_5452u64.to_le_bytes());
    // What it was: nothing (the game's own new-item record).
    r.put(0x68 + 0x28, &0x3A_FFF4_417Fu64.to_le_bytes());
    r.put(0x68 + 0x30, &0xFFFF_FFFFu64.to_le_bytes());
    r.put(0x68 + 0x38, &0xA121_2100_0000_0000u64.to_le_bytes());
    r.put(0x68 + 0x40, &0x0100_0001_A121_2100u64.to_le_bytes());
    r.put(0xD0, &0x9_0000_0001u64.to_le_bytes());
    let key = 0u32;
    let taken = game!(INV_APPLY_RECORD, fn(usize, usize, *const u32, *mut u8) -> bool)(map, inv, &key, r.ptr());
    format!("new item {hash:08X} x{amount} in {container:x} as {id1:x}: {} (result {})", if taken { "taken" } else { "refused" }, r.0[0x58])
}

/// Queues `count` of an item into the inventory, the way a pickup does; whether it was taken.
fn add_item(inv: usize, hash: u32, count: i32) -> bool {
    let mut req = Block::<0x88>::new();
    req.put(0x64, &hash.to_le_bytes());
    req.put(0x70, &0xBC93_F7C8u32.to_le_bytes()); // a pickup
    req.put(0x74, &count.to_le_bytes());
    req.put(0x78, &0xA121_2100u32.to_le_bytes()); // no slot asked
    let mut callback = Block::<0x70>::new();
    let mut txn = 0u32;
    game!(INV_ADD_WEAPON, fn(usize, *mut u32, *const u8, *const u8))(inv + super::INVENTORY_QUERY, &mut txn, req.ptr(), callback.ptr());
    txn != 0
}

/// The watch file's `trainer additem <hash> <count>`, on the game's thread.
pub(super) fn add_item_now(ped: usize, hash: u32, count: i32) {
    let inv = inventory(ped);
    let taken = inv != 0 && add_item(inv, hash, count);
    note(format!("item {hash:08X} x{count}: {}", if taken { "taken" } else { "refused" }));
}

/// Queues a weapon with ammunition into the inventory, the way a pickup does; whether it was taken.
fn add_weapon(inv: usize, hash: u32) -> bool {
    let mut req = Block::<0x88>::new();
    req.put(0x64, &hash.to_le_bytes());
    req.put(0x70, &0xBC93_F7C8u32.to_le_bytes()); // a pickup
    req.put(0x74, &AMMO.to_le_bytes());
    req.put(0x78, &0xA121_2100u32.to_le_bytes()); // no slot asked
    let mut callback = Block::<0x70>::new();
    let mut txn = 0u32;
    game!(INV_ADD_WEAPON, fn(usize, *mut u32, *const u8, *const u8))(inv + super::INVENTORY_QUERY, &mut txn, req.ptr(), callback.ptr());
    txn != 0
}

fn can_take(inv: usize, hash: u32) -> bool {
    let info = game!(WEAPON_INFO_FIND, fn(u32) -> usize)(hash);
    info != 0 && game!(INV_CAN_ADD_WEAPON, fn(usize, usize, u8) -> u8)(inv + super::INVENTORY_QUERY, info, 0) != 0
}

fn allow_weapons(ped: usize) {
    let id = entity_id(ped);
    let wm = game!(PED_WEAPON_MGR_COMPONENT, fn(u32) -> usize)(id);
    if wm != 0 && rd_u8(wm + WEAPON_MGR_ENABLED).is_some_and(|b| b & 0x20 != 0) {
        return;
    }
    let mut h = [0u64; 2];
    game!(super::ENTITY_TO_SCRIPT_HANDLE, fn(usize, *mut [u64; 2], i32))(ped, &mut h, 2);
    if h[0] != 0 {
        game!(super::PED_SET_WEAPONS_ENABLED, fn(*const [u64; 2], u64))(&h, 1);
    }
}

/// Puts an inventory item in the player's right hand.
fn draw(ped: usize, item: usize) {
    let id = entity_id(ped);
    let equip = game!(EQUIP_COMPONENT, fn(u32) -> usize)(id);
    let wm = game!(PED_WEAPON_MGR_COMPONENT, fn(u32) -> usize)(id);
    if equip != 0 && wm != 0 {
        let mut req = Block::<0x30>::new();
        let mode: u32 = if rd_u8(wm + WEAPON_MGR_EQUIP_MODE).is_some_and(|m| m & 0x10 != 0) { 1 } else { 2 };
        req.put(0, &mode.to_le_bytes());
        req.put(4, &3u32.to_le_bytes());
        req.put(0x0D, &[1, 1]);
        if game!(EQUIP_REQUEST, fn(usize, usize, u32, *mut u8) -> u8)(equip + 0x10, item + 0x20, 0, req.ptr()) != 0 {
            return;
        }
    }
    let (k0, k1) = (rd_u64(item + 0x20).unwrap_or(0), rd_u64(item + 0x28).unwrap_or(0));
    let key = [(k0 >> 32) as u32, k0 as u32, (k1 >> 32) as u32, k1 as u32];
    game!(EQUIP_INVENTORY_WEAPON, fn(usize, *const u32, i32, i32, u8, u8, i32))(ped, key.as_ptr(), 0, 0, 0, 1, 0);
}

// --- The world -------------------------------------------------------------------------------------

fn waypoint() -> Option<(f32, f32)> {
    let m = rd_u64(base() + WAYPOINT_MGR as usize)? as usize;
    if m == 0 || (rd_u64(m + 0x08)? == 0 && rd_u8(m + 0x2E)? == 0) {
        return None;
    }
    let (x, y) = (rd_f32(m + 0x14)?, rd_f32(m + 0x18)?);
    (x.is_finite() && y.is_finite()).then_some((x, y))
}

/// The ground below `from`, where its collision is loaded.
fn ground_z(from: [f32; 3]) -> Option<f32> {
    ground_hit(from).map(|(z, _)| z)
}

fn ground_hit(from: [f32; 3]) -> Option<(f32, f32)> {
    let pos = F4([from[0], from[1], from[2], 0.0]);
    let (mut z, mut normal) = (0.0f32, F4([0.0; 4]));
    let found = game!(GROUND_Z, fn(*const F4, *mut f32, *mut F4) -> u8)(&pos, &mut z, &mut normal);
    (found != 0 && z.is_finite()).then_some((z, normal.0[2]))
}

fn story_npc_spot(ped: usize) -> Option<([f32; 3], f32)> {
    let here = position(ped)?;
    let angle = heading(ped);
    let occupied: Vec<[f32; 3]> = live(super::PED_POOL).into_iter().chain(live(VEHICLE_POOL))
        .filter(|&entity| entity != ped).filter_map(position)
        .filter(|p| distance(p, &here) < 144.0).collect();
    for radius in [4.5, 3.0, 6.0, 2.0] {
        for offset in [0.0, 0.7, -0.7, 1.57, -1.57, std::f32::consts::PI] {
            let a = angle + offset;
            let x = here[0] - a.sin() * radius;
            let y = here[1] + a.cos() * radius;
            let Some((z, slope)) = ground_hit([x, y, here[2] + 2.0]) else { continue };
            let at = [x, y, z + 0.15];
            let rise = (z - here[2]).abs();
            // Some flat surfaces return a height but no normal. Only accept those on the player's floor.
            if slope.is_finite() && (slope >= 0.55 || (slope == 0.0 && rise <= 0.85)) && rise <= 2.25
                && occupied.iter().all(|p| distance(p, &at) > 2.25)
            {
                return Some((at, (a.to_degrees() + 180.0).rem_euclid(360.0)));
            }
        }
    }
    None
}

fn distance(a: &[f32; 3], b: &[f32; 3]) -> f32 {
    a.iter().zip(b).map(|(x, y)| (x - y).powi(2)).sum()
}

fn terrain_height(x: f32, y: f32) -> Option<f32> {
    let h = game!(HEIGHTMAP_HEIGHT, fn(f32, f32) -> f32)(x, y);
    (h != 0.0 && h.is_finite()).then_some(h)
}

fn ambient(ent: usize) -> bool {
    let population = rd_u32(ent + POPULATION).map_or(0, |p| (p >> 18) & 0xF);
    (1..=5).contains(&population) && game!(ENTITY_SCRIPT_OWNER, fn(usize) -> usize)(ent) == 0
}

fn near(ent: usize, c: [f32; 3], r: f32) -> bool {
    position(ent).is_some_and(|p| (p[0] - c[0]).powi(2) + (p[1] - c[1]).powi(2) + (p[2] - c[2]).powi(2) <= r * r)
}

/// Removes a few ambient vehicles and people around: (vehicles, people).
fn clear_area(ped: usize, keep: usize) -> (u32, u32) {
    let Some(c) = position(ped) else { return (0, 0) };
    let (mut vehicles, mut peds) = (0, 0);
    for v in live(VEHICLE_POOL) {
        if vehicles >= 30 {
            break;
        }
        if v != keep && near(v, c, CLEAR_RADIUS) && ambient(v) && game!(VEHICLE_NONRANDOM_OCCUPANT, fn(u32) -> u8)(entity_id(v)) == 0 {
            game!(VEHICLE_DELETE, fn(usize, u32))(v, 0);
            vehicles += 1;
        }
    }
    for p in live(super::PED_POOL) {
        if peds >= 10 {
            break;
        }
        if p != ped && near(p, c, CLEAR_RADIUS) && ambient(p) && game!(PED_CAN_BE_DELETED, fn(usize, u8, u8, u8, u8, u8, u8) -> u8)(p, 0, 0, 0, 0, 0, 0) != 0 {
            game!(PED_DELETE, fn(usize))(p);
            peds += 1;
        }
    }
    (vehicles, peds)
}

fn set_weather(hash: u32) -> bool {
    let idx = game!(WEATHER_INDEX, fn(u32) -> i32)(hash);
    if idx < 0 {
        return false;
    }
    game!(WEATHER_RESET_FORCED, fn(u8))(1);
    game!(WEATHER_SET_NOW_PERSIST, fn(u32, u8))(idx as u32, 0);
    true
}

// --- Keys, read on the game's thread (noclip) -------------------------------------------------------

fn key_down(vk: i32) -> bool {
    use windows_sys::Win32::UI::Input::KeyboardAndMouse::GetAsyncKeyState;
    // SAFETY: a plain query.
    unsafe { GetAsyncKeyState(vk) < 0 }
}

fn our_window() -> bool {
    use windows_sys::Win32::UI::WindowsAndMessaging::{GetForegroundWindow, GetWindowThreadProcessId};
    let mut process = 0;
    // SAFETY: plain queries; room for the answer.
    unsafe { GetWindowThreadProcessId(GetForegroundWindow(), &mut process) };
    process == std::process::id()
}

// --- On the game's thread ---------------------------------------------------------------------------

struct State {
    /// A teleport waiting for the ground: what moves (the player or the vehicle), whether a vehicle,
    /// where, the height it waits at, since when.
    teleport: Option<(usize, u32, bool, f32, f32, f32, u64)>,
    /// A vehicle asked of the game's cheat, to seat the player in: model, since when.
    seat: Option<(u64, u64)>,
    /// A vehicle model being streamed in before the cheat spawns it: model, its id, since when.
    loading: Option<(u64, u32, u64)>,
    /// Weapons given, to draw once they are in the inventory: whose, which, since when.
    arming: Vec<(usize, u32, u64)>,
    /// GIVE ALL WEAPONS: the weapons still to give, and (given, when the last was).
    giving: Vec<u32>,
    given: (usize, u64),
    /// Only resume a flight for the very same entity and pool generation.
    noclip: Option<Anchor>,
    glide_tick: u64,
    weather: Option<u32>,
    clock_applied: bool,
    slow_applied: bool,
    /// The vehicle made damage-proof, to put back when switched off.
    proofed: usize,
    clear_until: u64,
    cleared: (u32, u32),
    /// When the lists were last built, and how often.
    built: (u64, u32),
    checked: u64,
}

static STATE: Mutex<State> = Mutex::new(State {
    teleport: None,
    seat: None,
    loading: None,
    arming: Vec::new(),
    giving: Vec::new(),
    given: (0, 0),
    noclip: None,
    glide_tick: 0,
    weather: None,
    clock_applied: false,
    slow_applied: false,
    proofed: 0,
    clear_until: 0,
    cleared: (0, 0),
    built: (0, 0),
    checked: 0,
});

fn name_of_vehicle(model: u64) -> String {
    vehicles().iter().find(|(h, _)| *h == model).map_or_else(|| format!("{model:016X}"), |(_, n)| n.clone())
}

fn name_of_weapon(hash: u32) -> String {
    weapons().iter().find(|(h, _)| *h == hash).map_or_else(|| format!("{hash:08X}"), |(_, n)| n.clone())
}

/// Runs one [`Ask`] for the player `ped`.
pub(super) fn run(a: Ask, ped: usize, now: u64) {
    let mut s = lock(&STATE);
    match a {
        Ask::SpawnNpc(model) => {
            if ped_vehicle(ped).is_some() {
                note("get out of the vehicle first".to_owned());
            } else if let Some((at, facing)) = story_npc_spot(ped) {
                note(crate::story_npc::spawn(model, at, facing).to_owned());
            } else {
                note("no safe spot: move away from obstacles or try street level".to_owned());
            }
        }
        Ask::SpawnVehicle(model) => {
            if ped_vehicle(ped).is_some() {
                note("get out of the vehicle first".to_owned());
                return;
            }
            let mut id = INVALID_MODEL_ID;
            let arch = game!(GET_ARCHETYPE_FROM_HASH, fn(u64, *mut u32, u8) -> usize)(model, &mut id, 0);
            if arch == 0 || id & INVALID_MODEL_ID == INVALID_MODEL_ID || rd_u8(arch + MODEL_TYPE).is_none_or(|t| t & 7 != TYPE_VEHICLE) {
                note("the game does not know that vehicle".to_owned());
                return;
            }
            // The game's vehicle cheat loads a model that is not in memory itself and waits for it, here on a
            // worker of the game: the game hung (a white screen) and stopped itself (image+0x2215c35) with a
            // vehicle not already loaded (0.3.54-0.3.55: ASCOT PARAGON, INVETERO COQUETTE D10, AIRGATOR
            // AIRBOAT 09). The model is asked of the streamer first, and the cheat runs once it is in.
            if s.seat.is_some() || s.loading.is_some() {
                note("one vehicle at a time: wait for the last one".to_owned());
                return;
            }
            if game!(HAS_MODEL_LOADED, fn(u32) -> u8)(id) == 0 {
                call(REQUEST_MODEL, &mut [model, 0]);
                s.loading = Some((model, id, now));
                note(format!("{}: loading...", name_of_vehicle(model)));
                return;
            }
            game!(super::CHEAT_SPAWN_VEHICLE, fn(u64))(model);
            s.seat = Some((model, now));
            note(format!("{}: coming, you get in when it appears", name_of_vehicle(model)));
        }
        Ask::GiveWeapon(hash) => {
            let inv = inventory(ped);
            if inv == 0 {
                note("the player has no inventory now".to_owned());
                return;
            }
            allow_weapons(ped);
            let had = find_item(inv, hash) != 0;
            // One more than the inventory holds is what stopped the game (GIVE ALL in 0.3.54).
            if !had && !can_take(inv, hash) {
                note(format!("{}: no free slot for it", name_of_weapon(hash)));
                return;
            }
            if !add_weapon(inv, hash) && !had {
                note(format!("{}: the game refused it (a full slot?)", name_of_weapon(hash)));
                return;
            }
            s.arming.retain(|&(p, h, _)| (p, h) != (ped, hash));
            s.arming.push((ped, hash, now));
            note(format!("{} with {AMMO} rounds", name_of_weapon(hash)));
        }
        Ask::GiveAllWeapons => {
            let inv = inventory(ped);
            if inv == 0 {
                note("the player has no inventory now".to_owned());
                return;
            }
            allow_weapons(ped);
            let list: Vec<u32> = weapons().iter().map(|(h, _)| *h).collect();
            if list.is_empty() {
                note("the weapons list is not loaded yet: try again in a moment".to_owned());
                return;
            }
            // One at a time ([`GIVE_EVERY_MS`]), in [`service`].
            s.giving = list;
            s.given = (0, 0);
            note(format!("giving {} weapons, one at a time...", s.giving.len()));
        }
        Ask::ToWaypoint | Ask::GoTo(..) => {
            let to = match a {
                Ask::GoTo(x, y) => Some((x as f32, y as f32)),
                _ => waypoint(),
            };
            let Some((x, y)) = to else {
                note("no waypoint: mark one on the map first".to_owned());
                return;
            };
            let (ent, in_vehicle) = ped_vehicle(ped).map_or((ped, false), |v| (v, true));
            let high = terrain_height(x, y).map_or(600.0, |h| h + 10.0);
            set_position(ent, [x, y, high]);
            s.noclip = None;
            s.teleport = Some((ent, entity_id(ent), in_vehicle, x, y, high, now));
            note("to the waypoint: waiting for the ground to load".to_owned());
        }
        Ask::Ahead => {
            let ent = ped_vehicle(ped).unwrap_or(ped);
            let (Some(p), Some(f)) = (position(ent), forward(ent)) else { return };
            let to = [p[0] + f[0] * 10.0, p[1] + f[1] * 10.0, p[2] + 0.5];
            set_position(ent, to);
            if let Some(anchor) = &mut s.noclip {
                anchor.at = to;
            }
            note("10 m ahead".to_owned());
        }
        Ask::SavePlace => {
            let Some(p) = position(ped_vehicle(ped).unwrap_or(ped)) else { return };
            // Numbered after the player's own places (the built-in ones come first in the list).
            let n = places().iter().filter(|(n, p)| !built_in(n, *p)).count() + 1;
            places().push((format!("PLACE {n}"), p));
            save_places();
            note(format!("saved as place {n} ({:.0}, {:.0}, {:.0}) in teleports.txt", p[0], p[1], p[2]));
        }
        Ask::GoPlace(i) => {
            let Some((name, p)) = places().get(i).cloned() else { return };
            let (ent, in_vehicle) = ped_vehicle(ped).map_or((ped, false), |v| (v, true));
            set_position(ent, [p[0], p[1], p[2] + 0.5]);
            if in_vehicle {
                game!(VEHICLE_PLACE_ON_GROUND, fn(usize))(ent);
            }
            if let Some(anchor) = &mut s.noclip {
                anchor.at = p;
            }
            note(format!("at {name}"));
        }
        Ask::Flip => {
            let Some(veh) = ped_vehicle(ped) else {
                note("get in a vehicle first".to_owned());
                return;
            };
            let slot = rd_u64(rd_u64(veh).unwrap_or(0) as usize + VT_SET_HEADING).unwrap_or(0) as usize;
            if slot != base() + CVEHICLE_SET_HEADING.rva as usize {
                note("this kind of vehicle cannot be flipped".to_owned());
                return;
            }
            // SAFETY: the slot is the vehicle class's `SetHeading`, checked just above.
            let set_heading: extern "C" fn(usize, f32) = unsafe { std::mem::transmute(slot) };
            set_heading(veh, heading(veh));
            game!(VEHICLE_PLACE_ON_GROUND, fn(usize))(veh);
            note("back on its wheels".to_owned());
        }
        Ask::Boost | Ask::Brake => {
            let Some(veh) = ped_vehicle(ped) else {
                note("get in a vehicle first".to_owned());
                return;
            };
            let phys = game!(PHYSICS_COMPONENT, fn(u32) -> usize)(entity_id(veh));
            let Some(f) = forward(veh).filter(|_| phys != 0) else { return };
            let speed = if a == Ask::Brake { 0.0 } else { BOOST_SPEED };
            let v = F4([f[0] * speed, f[1] * speed, f[2] * speed, 0.0]);
            game!(PHYSICS_SET_VELOCITY, fn(usize, *const F4))(phys, &v);
            note(format!("vehicle speed: {:.0} km/h", speed * 3.6));
        }
        Ask::Hour(h) => {
            game!(CLOCK_SET_TIME, fn(i32, i32, i32))((h % 24) as i32, 0, 0);
            HOUR.store(h % 24, Ordering::Relaxed);
            note(format!("{:02}:00", h % 24));
        }
        Ask::Weather(Some(h)) => {
            if set_weather(h) {
                s.weather = Some(h);
                let name = weathers().iter().find(|(w, _)| *w == h).map_or_else(String::new, |(_, n)| n.clone());
                note(format!("weather {name}, held"));
            } else {
                note("the game has no such weather".to_owned());
            }
        }
        Ask::Weather(None) => {
            game!(WEATHER_CLEAR_PERSIST, fn())();
            s.weather = None;
            note("the weather changes by itself again".to_owned());
        }
        Ask::ArmEveryone => {
            // The game's own weapon collections (an inventory request for passers-by gave nothing, 0.3.54).
            let people = people_around(ped, 60.0, 40);
            let mut armed = 0;
            for (i, p) in people.iter().enumerate() {
                if let Some(h) = handle(*p) {
                    let collection = COLLECTIONS[(i + now as usize / 1000) % COLLECTIONS.len()];
                    call(GIVE_WEAPON_COLLECTION_TO_PED, &mut [h[0], h[1], u64::from(collection), COLLECTION_TYPE]);
                    armed += 1;
                }
            }
            note(format!("{armed} people around armed (the weapons arrive in a few seconds)"));
        }
        Ask::Riot => {
            let people: Vec<[u64; 2]> = people_around(ped, 60.0, 40).into_iter().filter_map(handle).collect();
            if people.len() < 2 {
                note("nobody around to fight".to_owned());
                return;
            }
            // Each one against the next (round): everyone is someone's target.
            for (i, h) in people.iter().enumerate() {
                fight(*h, people[(i + 1 + (now as usize / 1000) % (people.len() - 1)) % people.len()]);
            }
            note(format!("riot: {} people around fight each other", people.len()));
        }
        Ask::EveryoneAttacksYou => {
            let Some(me) = handle(ped) else { return };
            let people: Vec<[u64; 2]> = people_around(ped, 60.0, 40).into_iter().filter_map(handle).collect();
            for h in &people {
                fight(*h, me);
            }
            note(format!("{} people around attack you", people.len()));
        }
        Ask::LaunchCars => {
            let Some(c) = position(ped) else { return };
            let mine = ped_vehicle(ped).unwrap_or(0);
            let mut n = 0;
            for v in live(VEHICLE_POOL).into_iter().filter(|&v| v != mine && near(v, c, 60.0)).take(40) {
                let phys = game!(PHYSICS_COMPONENT, fn(u32) -> usize)(entity_id(v));
                if phys != 0 {
                    game!(PHYSICS_SET_VELOCITY, fn(usize, *const F4))(phys, &F4([0.0, 0.0, 28.0, 0.0]));
                    n += 1;
                }
            }
            note(format!("{n} vehicles thrown into the air"));
        }
        Ask::Bodyguards => {
            let Some(me) = handle(ped) else { return };
            let g = call_ret(GET_PED_GROUP_INDEX, &mut [me[0], me[1]], 2);
            let mut n = 0;
            for (i, p) in people_around(ped, 40.0, 3).into_iter().enumerate() {
                if let Some(h) = handle(p) {
                    call(SET_PED_AS_GROUP_MEMBER, &mut [h[0], h[1], g[0], g[1]]);
                    call(GIVE_WEAPON_COLLECTION_TO_PED, &mut [h[0], h[1], u64::from(COLLECTIONS[i % COLLECTIONS.len()]), COLLECTION_TYPE]);
                    n += 1;
                }
            }
            note(format!("{n} bodyguards"));
        }
        Ask::ExplodeCars => {
            let Some(c) = position(ped) else { return };
            let mine = ped_vehicle(ped).unwrap_or(0);
            let mut n = 0;
            for v in live(VEHICLE_POOL).into_iter().filter(|&v| v != mine && near(v, c, 30.0)).take(12) {
                if let Some(h) = handle(v) {
                    call(EXPLODE_VEHICLE, &mut [h[0], h[1], 1, 0, 0, 0]);
                    n += 1;
                }
            }
            note(format!("{n} vehicles blown up"));
        }
        Ask::ExplosionAhead => {
            let ent = ped_vehicle(ped).unwrap_or(ped);
            let (Some(p), Some(f)) = (position(ent), forward(ent)) else { return };
            let d = f32::from_bits(EXPLOSION_AHEAD.load(Ordering::Relaxed));
            let v = vcells([p[0] + f[0] * d, p[1] + f[1] * d, p[2]]);
            // A grenade's kind (0), full damage, heard, seen, the camera shaken.
            let kind = EXPLOSION_KIND.load(Ordering::Relaxed);
            call(ADD_EXPLOSION, &mut [v[0], v[1], u64::from(kind), fcell(1.0), 1, 0, fcell(1.0)]);
            note(format!("an explosion of kind {kind} {d} m ahead"));
        }
        Ask::AddAmount { hash, amount, n } => note(add_amount(ped, hash, amount, n)),
        Ask::CreateItem { hash, amount, container, slot } => note(create_item(ped, hash, amount, container, slot)),
        Ask::AddToId { id, amount, key } => note(add_to_id(ped, id, amount, key)),
        Ask::ListInventory => note(list_inventory(ped)),
        Ask::ListListeners => note(list_listeners(ped)),
        Ask::AddMoney(amount) => note(add_money(ped, amount)),
        Ask::Capacity { hash, set } => note(capacity(ped, hash, set)),
        Ask::CarMine => {
            let Some(h) = ped_vehicle(ped).and_then(handle) else {
                note("not in a vehicle".to_owned());
                return;
            };
            call(SET_VEHICLE_IS_STOLEN, &mut [h[0], h[1], 0]);
            call(SET_VEHICLE_HAS_BEEN_OWNED_BY_PLAYER, &mut [h[0], h[1], 1]);
            call(SET_VEHICLE_INFLUENCES_WANTED_LEVEL, &mut [h[0], h[1], 0]);
            call(SET_VEHICLE_DOORS_LOCKED, &mut [h[0], h[1], 1]);
            note("this vehicle is yours now".to_owned());
        }
        Ask::UnlockCars => {
            let Some(c) = position(ped) else { return };
            let mut n = 0;
            for v in live(VEHICLE_POOL).into_iter().filter(|&v| near(v, c, 40.0)).take(30) {
                if let Some(h) = handle(v) {
                    call(SET_VEHICLE_DOORS_LOCKED, &mut [h[0], h[1], 1]);
                    n += 1;
                }
            }
            note(format!("{n} vehicles unlocked"));
        }
        Ask::PutOutFires => {
            let Some(c) = position(ped) else { return };
            let v = vcells(c);
            call(STOP_FIRE_IN_RANGE, &mut [v[0], v[1], fcell(80.0)]);
            note("fires put out".to_owned());
        }
        Ask::CallOffPolice => {
            call(CANCEL_ALL_POLICE_REPORTS, &mut []);
            note("police reports called off".to_owned());
        }
        Ask::DryOff => {
            if let Some(h) = handle(ped) {
                call(SET_PED_WETNESS_AMOUNT, &mut [h[0], h[1], fcell(0.0)]);
            }
            note("dry".to_owned());
        }
        Ask::ProbeScripts => {
            let names: Vec<String> = PROBE.lock().map(|mut p| std::mem::take(&mut *p)).unwrap_or_default();
            let mut found = Vec::new();
            for n in &names {
                let r = call_ret(DOES_SCRIPT_WITH_NAME_HASH_EXIST, &mut [u64::from(joaat(n))], 1);
                if r[0] & 0xFF != 0 {
                    found.push(n.as_str());
                }
            }
            note(format!("scripts: {} asked, found {}: {}", names.len(), found.len(), found.join(" ")));
        }
        Ask::PopHeads => {
            let mut n = 0;
            for p in people_around(ped, 40.0, 20) {
                if let Some(h) = handle(p) {
                    call(EXPLODE_PED_HEAD, &mut [h[0], h[1], 0]);
                    n += 1;
                }
            }
            note(format!("{n} heads"));
        }
        Ask::HandsUp | Ask::Cower => {
            let Some(me) = handle(ped) else { return };
            let mut n = 0;
            for p in people_around(ped, 40.0, 30) {
                if let Some(h) = handle(p) {
                    if a == Ask::HandsUp {
                        call(TASK_HANDS_UP, &mut [h[0], h[1], 15_000, me[0], me[1], 1_000, 0]);
                    } else {
                        call(TASK_COWER, &mut [h[0], h[1], 15_000, me[0], me[1], 0]);
                    }
                    n += 1;
                }
            }
            note(format!("{n} people"));
        }
        Ask::LaunchPeople => {
            let Some(c) = position(ped) else { return };
            let mut n = 0;
            for p in live(super::PED_POOL).into_iter().filter(|&p| p != ped && near(p, c, 40.0)).take(40) {
                if let Some(at) = position(p) {
                    set_position(p, [at[0], at[1], at[2] + 18.0]);
                    n += 1;
                }
            }
            note(format!("{n} people thrown into the air"));
        }
        Ask::ClearArea => {
            s.clear_until = now + 3000;
            s.cleared = (0, 0);
            note("clearing the area...".to_owned());
        }
    }
}

/// What is held and pending, on every call of the hook.
pub(super) fn service(ped: usize, now: u64) {
    apply_density();
    apply_wind(now);
    let mut s = lock(&STATE);
    // The lists: at once, then every 20 s for a few minutes while the game loads names.
    let missing = weapons().is_empty() || weathers().is_empty();
    if (s.built.1 < 12 || missing) && (s.built.1 == 0 || now.saturating_sub(s.built.0) > 20_000) {
        s.built = (now, s.built.1 + 1);
        if works(&[VEHICLE_MODEL_HASH_AT, TEXT_GET_STRING]) {
            let v = build_vehicles();
            if v.len() >= vehicles().len() {
                *vehicles() = v;
            }
        }
        if works(Ask::GiveAllWeapons.needs()) {
            let w = build_weapons();
            if w.len() >= weapons().len() {
                *weapons() = w;
            }
        }
        if works(Ask::Weather(None).needs()) {
            let w = build_weathers();
            if !w.is_empty() {
                *weathers() = w;
            }
        }
        if s.built.1 == 1 {
            tracing::warn!(vehicles = vehicles().len(), weapons = weapons().len(), weathers = weathers().len(), "trainer: the game's lists");
        }
    }
    if works(&[CLOCK_SET_TIME])
        && let Some(h) = rd_u32(base() + GAME_CLOCK as usize + 0x10)
    {
        HOUR.store(h, Ordering::Relaxed);
    }
    // A teleport: held up there until the ground has loaded, then put on it.
    if let Some((ent, id, in_vehicle, x, y, high, since)) = s.teleport {
        if ped_vehicle(ped).unwrap_or(ped) != ent || entity_id(ent) != id {
            s.teleport = None;
            note("teleport stopped: vehicle or player changed".to_owned());
        } else if let Some(z) = ground_z([x, y, high + 50.0]) {
            set_position(ent, [x, y, z + 1.0]);
            if in_vehicle {
                game!(VEHICLE_PLACE_ON_GROUND, fn(usize))(ent);
            }
            s.teleport = None;
            note(format!("at the waypoint ({x:.0}, {y:.0}, {z:.0})"));
        } else if now.saturating_sub(since) > 8000 {
            s.teleport = None;
            note("the ground there did not load in time: you may fall".to_owned());
        } else {
            set_position(ent, [x, y, high]);
        }
    }
    // A vehicle's model streamed in: then the game's vehicle cheat (which finds it in memory).
    if let Some((model, id, since)) = s.loading {
        if game!(HAS_MODEL_LOADED, fn(u32) -> u8)(id) != 0 {
            s.loading = None;
            if ped_vehicle(ped).is_none() {
                game!(super::CHEAT_SPAWN_VEHICLE, fn(u64))(model);
                s.seat = Some((model, now));
                note(format!("{}: coming, you get in when it appears", name_of_vehicle(model)));
            }
        } else if now.saturating_sub(since) > 15_000 {
            s.loading = None;
            note(format!("{}: the game did not load it in 15 s; try again or another one", name_of_vehicle(model)));
        }
    }
    // The vehicle asked for: the player in it once it appears beside them.
    if let Some((model, since)) = s.seat {
        let here = position(ped);
        let found = here.and_then(|c| {
            live(VEHICLE_POOL)
                .into_iter()
                .filter(|&v| model_of(v) == model && near(v, c, 30.0))
                .min_by(|&a, &b| {
                    let d = |v: usize| position(v).map_or(f32::MAX, |p| (p[0] - c[0]).powi(2) + (p[1] - c[1]).powi(2));
                    d(a).total_cmp(&d(b))
                })
        });
        if let Some(veh) = found {
            game!(PED_INTO_VEHICLE, fn(usize, usize, u8, u32))(ped, veh, 0, 0);
            s.seat = None;
            note(format!("in the {}", name_of_vehicle(model)));
        } else if now.saturating_sub(since) > 6000 {
            s.seat = None;
            note("the vehicle did not appear (the game may refuse here, or it is beside you unseated)".to_owned());
        }
    }
    // Weapons given: drawn once they are in the inventory (a few a call; people may have gone).
    if !s.arming.is_empty() {
        let peds = live(super::PED_POOL);
        let mut drawn = 0;
        s.arming.retain(|&(who, hash, since)| {
            if !peds.contains(&who) {
                return false;
            }
            let inv = inventory(who);
            if drawn >= 4 || inv == 0 {
                return now.saturating_sub(since) < 8000;
            }
            let item = find_item(inv, hash);
            if item == 0 {
                return now.saturating_sub(since) < 8000;
            }
            allow_weapons(who);
            draw(who, item);
            drawn += 1;
            false
        });
    }
    if !s.giving.is_empty() && now.saturating_sub(s.given.1) >= GIVE_EVERY_MS {
        let inv = inventory(ped);
        // The next one the player can take (the others are passed over now, not tried).
        while let Some(h) = s.giving.pop() {
            if inv != 0 && can_take(inv, h) {
                if add_weapon(inv, h) {
                    s.given.0 += 1;
                }
                break;
            }
        }
        s.given.1 = now;
        if s.giving.is_empty() {
            note(format!("{} weapons given ({AMMO} rounds each); the rest the player has or has no slot for", s.given.0));
        }
    }
    if now < s.clear_until {
        let keep = ped_vehicle(ped).unwrap_or(0);
        let (v, p) = clear_area(ped, keep);
        s.cleared.0 += v;
        s.cleared.1 += p;
        if s.clear_until.saturating_sub(now) < 100 {
            note(format!("cleared {} vehicles and {} people", s.cleared.0, s.cleared.1));
        }
    }
    frame_switches(ped);
    noclip(&mut s, ped, now);
    if s.noclip.is_none() && s.teleport.is_none() {
        glide(ped, now.saturating_sub(s.glide_tick));
        super_jump(ped);
    }
    s.glide_tick = now;
    if now.saturating_sub(s.checked) < 500 {
        return;
    }
    new_switches(ped);
    naked::tick(ped);
    s.checked = now;
    // Held: a stopped clock, slow motion, the weather, the vehicle's damage.
    if available(Toggle::FreezeClock) {
        let on = is_on(Toggle::FreezeClock);
        if on || s.clock_applied {
            cheats::write(base() + CLOCK_PAUSED_BY_SCRIPT as usize, &[u8::from(on)]);
            s.clock_applied = on;
        }
    }
    if slow_available() {
        let scale = slow();
        if (scale != 1.0 || s.slow_applied) && rd_u8(base() + TIME_WARP_BLOCKED as usize) == Some(0) {
            game!(TIME_SCALE_SET, fn(f32))(scale);
            s.slow_applied = scale != 1.0;
        }
    }
    if let Some(h) = s.weather {
        let idx = game!(WEATHER_INDEX, fn(u32) -> i32)(h);
        if idx >= 0 && rd_u32(base() + WEATHER_PERSIST as usize).map(|p| p as i32) != Some(idx) {
            set_weather(h);
        }
    }
    if available(Toggle::CarNoDamage) {
        let world = rd_u64(base() + ECS_WORLD as usize).unwrap_or(0) as usize;
        let proof = |veh: usize, on: bool| {
            let hc = game!(HEALTH_COMPONENT_CREATE, fn(usize, usize) -> usize)(world, veh);
            if hc != 0
                && let Some(b) = rd_u8(hc + VEHICLE_DAMAGE_PROOF)
            {
                let b = if on { b | DAMAGE_PROOF_ALL } else { b & !DAMAGE_PROOF_ALL };
                cheats::write(hc + VEHICLE_DAMAGE_PROOF, &[b]);
            }
        };
        let veh = ped_vehicle(ped).unwrap_or(0);
        if world != 0 {
            if is_on(Toggle::CarNoDamage) && veh != 0 {
                if s.proofed != 0 && s.proofed != veh && live(VEHICLE_POOL).contains(&s.proofed) {
                    proof(s.proofed, false);
                }
                proof(veh, true);
                s.proofed = veh;
            } else if !is_on(Toggle::CarNoDamage) && s.proofed != 0 {
                if live(VEHICLE_POOL).contains(&s.proofed) {
                    proof(s.proofed, false);
                }
                s.proofed = 0;
            }
        }
    }
}

/// `Toggle::SuperJump`: when the player starts a jump, it goes three times as high.
fn super_jump(ped: usize) {
    if !(is_on(Toggle::SuperJump) && available(Toggle::SuperJump)) {
        return;
    }
    let Some(h) = handle(ped) else { return };
    let jumping = call_ret(IS_PED_JUMPING, &mut [h[0], h[1]], 1)[0] & 0xFF != 0;
    if jumping && !JUMPING.swap(true, Ordering::Relaxed) {
        let f = forward(ped).unwrap_or([0.0; 3]);
        let v = vcells([f[0] * 5.0, f[1] * 5.0, 13.0]);
        call(SET_ENTITY_VELOCITY, &mut [h[0], h[1], v[0], v[1]]);
    } else if !jumping {
        JUMPING.store(false, Ordering::Relaxed);
    }
}

/// The new switches on the player and the player's vehicle; one turned off is put back once.
fn new_switches(ped: usize) {
    let bit = |t: Toggle| 1u32 << t as u32;
    let applied = APPLIED.load(Ordering::Relaxed);
    let mut now_applied = 0;
    let me = handle(ped);
    let car = ped_vehicle(ped).and_then(handle);
    for t in [
        Toggle::NoRagdoll, Toggle::Invisible, Toggle::InfiniteBreath, Toggle::TyresProof, Toggle::AutoRepair, Toggle::FastCar,
        Toggle::StrongCar, Toggle::CleanCar, Toggle::Drunk, Toggle::NoGravity, Toggle::Ignored, Toggle::FastHeal,
        Toggle::BikeGrip, Toggle::Ghost, Toggle::Unflinching,
    ] {
        if !available(t) {
            continue;
        }
        let on = is_on(t);
        if !on && applied & bit(t) == 0 {
            continue;
        }
        let target = match t {
            Toggle::TyresProof | Toggle::AutoRepair | Toggle::FastCar | Toggle::StrongCar | Toggle::CleanCar => car,
            _ => me,
        };
        let Some(h) = target else { continue };
        match t {
            Toggle::NoRagdoll => call(SET_PED_CAN_RAGDOLL, &mut [h[0], h[1], u64::from(!on)]),
            Toggle::Invisible => call(SET_ENTITY_VISIBLE, &mut [h[0], h[1], u64::from(!on)]),
            Toggle::InfiniteBreath => call(SET_PED_MAX_TIME_UNDERWATER, &mut [h[0], h[1], fcell(if on { 100_000.0 } else { 10.0 })]),
            Toggle::TyresProof => call(SET_VEHICLE_TYRES_CAN_BURST, &mut [h[0], h[1], u64::from(!on)]),
            Toggle::AutoRepair if on => call(SET_VEHICLE_FIXED, &mut [h[0], h[1]]),
            Toggle::FastCar => call(MODIFY_VEHICLE_TOP_SPEED, &mut [h[0], h[1], fcell(if on { 60.0 } else { 0.0 })]),
            Toggle::StrongCar => {
                call(SET_ENTITY_INVINCIBLE, &mut [h[0], h[1], u64::from(on)]);
                call(SET_VEHICLE_CAN_BE_VISIBLY_DAMAGED, &mut [h[0], h[1], u64::from(!on)]);
                call(SET_VEHICLE_STRONG, &mut [h[0], h[1], u64::from(on)]);
                call(SET_VEHICLE_WHEELS_CAN_BREAK, &mut [h[0], h[1], u64::from(!on)]);
            }
            Toggle::CleanCar if on => {
                call(SET_VEHICLE_DIRT_LEVEL, &mut [h[0], h[1], fcell(0.0)]);
                call(SET_VEHICLE_MUD_LEVEL, &mut [h[0], h[1], fcell(0.0)]);
            }
            Toggle::Drunk => call(SET_PED_DRUNKNESS, &mut [h[0], h[1], u64::from(on), fcell(if on { 1.0 } else { 0.0 })]),
            Toggle::NoGravity => call(SET_PED_GRAVITY, &mut [h[0], h[1], u64::from(!on)]),
            Toggle::Ignored => call(SET_EVERYONE_IGNORE_PLAYER, &mut [h[0], h[1], u64::from(on)]),
            Toggle::FastHeal => call(SET_PLAYER_HEALTH_RECHARGE_MULTIPLIER, &mut [0, fcell(if on { 20.0 } else { 1.0 })]),
            Toggle::BikeGrip => {
                call(SET_PED_CAN_BE_KNOCKED_OFF_VEHICLE, &mut [h[0], h[1], u64::from(on)]);
                for &(flag, when_on) in BIKE_GRIP_FLAGS {
                    call(SET_PED_CONFIG_FLAG, &mut [h[0], h[1], flag, u64::from(on == when_on)]);
                }
            }
            Toggle::Ghost if on => call(SET_ENTITY_ALPHA, &mut [h[0], h[1], 90, 0]),
            Toggle::Ghost => call(RESET_ENTITY_ALPHA, &mut [h[0], h[1]]),
            Toggle::Unflinching => {
                for &(flag, when_on) in NO_FLINCH_FLAGS {
                    call(SET_PED_CONFIG_FLAG, &mut [h[0], h[1], flag, u64::from(on == when_on)]);
                }
            }
            _ => {}
        }
        if on {
            now_applied |= bit(t);
        }
    }
    APPLIED.store(now_applied, Ordering::Relaxed);
}

/// Reapply every-frame toggles before the service's slower persistent-toggle pass.
fn frame_switches(ped: usize) {
    for t in FRAME_TOGGLES {
        if !is_on(t) || !available(t) {
            continue;
        }
        let native = match t {
            Toggle::PeopleFlee => SET_ALL_RANDOM_PEDS_FLEE_THIS_FRAME,
            Toggle::NeutralPedsFlee => SET_ALL_NEUTRAL_RANDOM_PEDS_FLEE_THIS_FRAME,
            _ => continue,
        };
        if let Some(h) = handle(ped) {
            call(native, &mut [h[0], h[1]]);
        }
    }
}

fn glide(ped: usize, elapsed: u64) {
    use windows_sys::Win32::UI::Input::KeyboardAndMouse::VK_SPACE;
    if !is_on(Toggle::FlyingCar) || !available(Toggle::FlyingCar)
        || crate::cheats::CHEATS_OPEN.load(Ordering::Relaxed) || !our_window() || !key_down(i32::from(VK_SPACE)) {
        return;
    }
    let Some(h) = ped_vehicle(ped).and_then(handle) else { return };
    let Some(dir) = camera_dir() else { return };
    let speed = f32::from_bits(call_ret(GET_ENTITY_SPEED, &mut [h[0], h[1]], 1)[0] as u32);
    if let Some(v) = flight::glide(speed, dir, key_down(0x57), key_down(0x53), elapsed) {
        let v = vcells(v);
        call(SET_ENTITY_VELOCITY, &mut [h[0], h[1], v[0], v[1]]);
    }
}

#[derive(Clone, Copy)]
struct Anchor {
    at: [f32; 3],
    last: u64,
    target: (usize, u32),
}

impl Anchor {
    fn current(&self, target: (usize, u32), now: u64) -> bool {
        self.target == target && now.saturating_sub(self.last) < 1000
    }
}

#[test]
fn noclip_never_carries_over_a_stale_position() {
    let a = Anchor { at: [0.0; 3], last: 100, target: (1, 7) };
    assert!(a.current((1, 7), 120));
    assert!(!a.current((2, 7), 120));
    assert!(!a.current((1, 8), 120));
    assert!(!a.current((1, 7), 2100));
}

/// Noclip: the player (or the vehicle) held in the air and moved by the keys, through walls.
fn noclip(s: &mut State, ped: usize, now: u64) {
    let on = is_on(Toggle::Noclip);
    if !on && s.noclip.is_none() {
        return;
    }
    if !available(Toggle::Noclip) {
        s.noclip = None;
        return;
    }
    let ent = ped_vehicle(ped).unwrap_or(ped);
    let target = (ent, entity_id(ent));
    s.noclip = s.noclip.filter(|a| a.current(target, now));
    if !on {
        if let Some(Anchor { at, .. }) = s.noclip.take() {
            // Down onto the ground below, not a fall from the height it was flying at.
            if let Some(z) = ground_z([at[0], at[1], at[2] + 2.0]) {
                set_position(ent, [at[0], at[1], z + 1.0]);
            }
            note("noclip off".to_owned());
        }
        return;
    }
    if s.teleport.is_some() {
        return;
    }
    let Some(Anchor { mut at, last, .. }) = s.noclip.or_else(|| position(ent).map(|at| Anchor { at, last: now, target })) else { return };
    let dt = (now.saturating_sub(last).min(100) as f32) / 1000.0;
    let menu = crate::cheats::CHEATS_OPEN.load(Ordering::Relaxed);
    if !menu && our_window() {
        use windows_sys::Win32::UI::Input::KeyboardAndMouse::{VK_CONTROL, VK_MENU, VK_SHIFT, VK_SPACE};
        let speed = noclip_speed(key_down(i32::from(VK_SHIFT)), key_down(i32::from(VK_MENU))) * dt;
        let facing = forward(ent).unwrap_or([0.0, 1.0, 0.0]);
        let (w, a, sd, d) = (key_down(0x57), key_down(0x41), key_down(0x53), key_down(0x44));
        let dz = f32::from(u8::from(key_down(i32::from(VK_SPACE)))) - f32::from(u8::from(key_down(i32::from(VK_CONTROL))));
        // Where the camera looks when available. The same key mapping applies in the facing-direction fallback.
        let v = noclip_step(camera_dir(), facing, w, a, sd, d, dz > 0.0, dz < 0.0);
        at = [at[0] + v[0] * speed, at[1] + v[1] * speed, at[2] + v[2] * speed];
    }
    if s.noclip.is_none() {
        note("noclip on: WASD level, SPACE/CTRL vertical; SHIFT fast, ALT precision".to_owned());
    }
    set_position(ent, at);
    s.noclip = Some(Anchor { at, last: now, target });
}

#[cfg(test)]
mod tests {
    use super::*;

    fn close(a: [f32; 3], b: [f32; 3]) -> bool {
        a.iter().zip(b).all(|(x, y)| (x - y).abs() < 1e-4)
    }

    #[test]
    fn noclip_flies_where_the_camera_looks() {
        // Pitch does not tilt WASD. Space and Ctrl handle vertical flight separately.
        assert!(close(fly_step(cam_dir([0.0, 0.0, 0.0]), true, false, false, false), [0.0, 1.0, 0.0]));
        assert!(close(fly_step(cam_dir([90.0, 0.0, 0.0]), true, false, false, false), [0.0, 1.0, 0.0]));
        assert!(close(fly_step(cam_dir([-90.0, 0.0, 0.0]), false, false, true, false), [0.0, -1.0, 0.0]));
        // D goes to the camera's right, level, whatever the pitch; nothing held, nothing moves.
        assert!(close(fly_step(cam_dir([45.0, 0.0, 0.0]), false, false, false, true), [1.0, 0.0, 0.0]));
        assert!(close(fly_step(cam_dir([0.0, 0.0, 0.0]), false, false, false, false), [0.0, 0.0, 0.0]));
    }

    #[test]
    fn noclip_speed_has_sprint_and_precision_modes() {
        assert_eq!(noclip_speed(false, false), 8.0);
        assert_eq!(noclip_speed(true, false), 32.0);
        assert_eq!(noclip_speed(false, true), 2.0);
        assert_eq!(noclip_speed(true, true), 2.0, "precision mode wins when both modifiers are held");
    }

    #[test]
    fn frame_toggles_include_the_per_frame_people_flee_cheat() {
        assert!(FRAME_TOGGLES.contains(&Toggle::PeopleFlee));
        assert!(FRAME_TOGGLES.contains(&Toggle::NeutralPedsFlee));
        assert!(!FRAME_TOGGLES.contains(&Toggle::NoRagdoll));
    }

    #[test]
    fn native_handlers_are_unique_and_the_neutral_flee_native_is_checked() {
        let names: std::collections::HashSet<_> = NATIVES.iter().map(|n| n.site.name).collect();
        let rvas: std::collections::HashSet<_> = NATIVES.iter().map(|n| n.site.rva).collect();
        let hashes: std::collections::HashSet<_> = NATIVES.iter().map(|n| n.hash).collect();
        assert_eq!(names.len(), NATIVES.len());
        assert_eq!(rvas.len(), NATIVES.len());
        assert_eq!(hashes.len(), NATIVES.len());
        assert!(NATIVES.iter().all(|n| n.site.rva > 0x0100_0000 && n.hash != 0));
        assert!(Toggle::NeutralPedsFlee
            .needs()
            .iter()
            .any(|site| site.name == SET_ALL_NEUTRAL_RANDOM_PEDS_FLEE_THIS_FRAME.site.name));
    }

    #[test]
    fn noclip_fallback_uses_each_direction_and_keeps_diagonal_speed_steady() {
        let facing_north = [0.0, 1.0, 0.0];
        assert!(close(noclip_step(None, facing_north, true, false, false, false, false, false), [0.0, 1.0, 0.0]));
        assert!(close(noclip_step(None, facing_north, false, true, false, false, false, false), [-1.0, 0.0, 0.0]));
        assert!(close(noclip_step(None, facing_north, false, false, true, false, false, false), [0.0, -1.0, 0.0]));
        assert!(close(noclip_step(None, facing_north, false, false, false, true, false, false), [1.0, 0.0, 0.0]));
        let diagonal = std::f32::consts::FRAC_1_SQRT_2;
        assert!(close(noclip_step(None, facing_north, true, false, false, true, false, false), [diagonal, diagonal, 0.0]));
    }

    #[test]
    fn noclip_vertical_controls_combine_with_camera_movement_at_the_same_speed() {
        let diagonal = std::f32::consts::FRAC_1_SQRT_2;
        assert!(close(noclip_step(Some(cam_dir([0.0, 0.0, 0.0])), [1.0, 0.0, 0.0], false, false, false, false, true, false), [0.0, 0.0, 1.0]));
        assert!(close(noclip_step(Some(cam_dir([0.0, 0.0, 0.0])), [1.0, 0.0, 0.0], true, false, false, false, true, false), [0.0, diagonal, diagonal]));
    }

    #[test]
    fn wind_steps_go_from_the_games_own_to_a_storm_and_stop_at_the_ends() {
        assert_eq!(wind_step(None, 1), Some(0.0));
        assert_eq!(wind_step(Some(0.0), 1), Some(5.0));
        assert_eq!(wind_step(Some(40.0), 1), Some(40.0));
        assert_eq!(wind_step(Some(0.0), -1), None);
        assert_eq!(wind_step(None, -1), None);
    }

    #[test]
    fn every_toggle_has_a_name_and_the_list_has_them_all_once() {
        let names: std::collections::HashSet<_> = Toggle::ALL.iter().map(|t| t.label()).collect();
        assert_eq!(names.len(), Toggle::ALL.len());
        assert!(Toggle::ALL.iter().enumerate().all(|(i, &t)| t as usize == i));
    }

    #[test]
    fn places_are_read_back() {
        let p = parse_places("# x\nHome | 1.5 -2 30\nbad line\nNo z | 1 2\nFriend's car | 10 20 3 # note\n");
        assert_eq!(p, vec![("HOME".to_owned(), [1.5, -2.0, 30.0]), ("FRIENDS CAR".to_owned(), [10.0, 20.0, 3.0])]);
    }

    #[test]
    fn names_fit_the_menu_font() {
        assert_eq!(clean("Fast  red car"), "FAST RED CAR");
        assert_eq!(clean("Game's   cheat"), "GAMES CHEAT");
        assert_eq!(clean("Café_Racer"), "CAF RACER");
    }

    #[test]
    fn slow_motion_goes_round() {
        SLOW.store(0, Ordering::Relaxed);
        step_slow(-1);
        assert_eq!(slow(), 0.15);
        step_slow(1);
        assert_eq!(slow(), 1.0);
    }
}
