//! The game's world as the trainer knows it from VIper's map of the 1.0.2.1 exe: the player, the ped and vehicle
//! pools, where an entity is, its script handle. Code that uses these checks [`broken`] first.

use crate::mem::{rd_bytes, rd_u32, rd_u64};
use crate::site::{self, Site};

/// `FIND_PLAYER_PED` reads the player's ped from this global.
const LOCAL_PLAYER_PED: u32 = 0x0AB5_6E38;
/// The pools `PED_FROM_ID` and `VEHICLE_FROM_ID` read.
const PED_POOL: u32 = 0x0ABB_6918;
const VEHICLE_POOL: u32 = 0x0ABB_E8C8;
const POOL_STORAGE: usize = 0x00;
const POOL_STRIDE: usize = 0x08;
const POOL_CAPACITY: usize = 0x0C;
const POOL_FLAGS: usize = 0x28;
const POOL_LIVE_MASK: usize = 0x30;
const POSITION: usize = 0x70;
const ENTITY_ID: usize = 0x9C;
const POPULATION: usize = 0xE8;

pub const FIND_PLAYER_PED: Site = Site { name: "FIND_PLAYER_PED", rva: 0x004B_0330, bytes: &[0x84, 0xc9, 0x75, 0x08, 0x48, 0x8b, 0x05, 0xfd, 0x6a, 0x6a, 0x0a, 0xc3] };
pub const PED_FROM_ID: Site = Site {
    name: "PED_FROM_ID",
    rva: 0x0082_65C0,
    bytes: &[0x48, 0x8b, 0x15, 0x51, 0x03, 0x39, 0x0a, 0x89, 0xc8, 0x25, 0xff, 0xff, 0x01, 0x00, 0x0f, 0xaf, 0x42, 0x08, 0x48, 0x03, 0x02, 0xc3],
};
pub const VEHICLE_FROM_ID: Site = Site { name: "VEHICLE_FROM_ID", rva: 0x00BC_0170, bytes: &[0x81, 0xf9, 0xff, 0xff, 0x01, 0x00, 0x75, 0x03, 0x31, 0xc0, 0xc3, 0x48, 0x8b, 0x15, 0x46, 0xe7, 0xff, 0x09] };
pub const ENTITY_TO_SCRIPT_HANDLE: Site = Site {
    name: "ENTITY_TO_SCRIPT_HANDLE",
    rva: 0x002A_6520,
    bytes: &[0x41, 0x56, 0x56, 0x57, 0x53, 0x48, 0x83, 0xec, 0x38, 0xc5, 0xf8, 0x57, 0xc0, 0x48, 0x89, 0xd6],
};
pub const ENTITY_SCRIPT_OWNER: Site = Site {
    name: "ENTITY_SCRIPT_OWNER",
    rva: 0x00B8_2E60,
    bytes: &[0x48, 0x83, 0xec, 0x28, 0xe8, 0x37, 0x91, 0x2b, 0x04, 0x8b, 0x15, 0xcd, 0x09, 0xf6, 0x09, 0x48, 0x89, 0xc1, 0xe8, 0xb9, 0xc5, 0x30, 0x04, 0x48],
};
pub const SITES: &[Site] = &[FIND_PLAYER_PED, PED_FROM_ID, VEHICLE_FROM_ID, ENTITY_TO_SCRIPT_HANDLE, ENTITY_SCRIPT_OWNER];

/// The sites of this module that are not as the 1.0.2.1 exe has them.
pub fn broken(base: usize) -> Vec<&'static str> {
    SITES.iter().filter(|s| !site::matches(base, s)).map(|s| s.name).collect()
}

fn plausible(p: usize) -> bool {
    (0x1_0000..0x7FFF_FFFF_0000).contains(&p) && p & 7 == 0
}

/// The player's ped.
pub fn player(base: usize) -> Option<usize> {
    let ped = rd_u64(base + LOCAL_PLAYER_PED as usize)? as usize;
    if !plausible(ped) { return None; }
    let pool = rd_u64(base + PED_POOL as usize)? as usize;
    if !plausible(pool) { return None; }
    let storage = rd_u64(pool + POOL_STORAGE)? as usize;
    let stride = rd_u32(pool + POOL_STRIDE)? as usize;
    let cap = rd_u32(pool + POOL_CAPACITY)? as usize;
    let offset = ped.checked_sub(storage)?;
    if !plausible(storage) || stride == 0 || !offset.is_multiple_of(stride) || offset / stride >= cap {
        return None;
    }
    let flags = rd_u64(pool + POOL_FLAGS)? as usize;
    if !plausible(flags) { return None; }
    let flag = rd_u32(flags.checked_add(4 * (offset / stride))?)?;
    let mask = rd_u32(pool + POOL_LIVE_MASK)?;
    (mask != 0 && flag & mask == mask).then_some(ped)
}

/// The slots whose flags have every bit of `mask` (a pool's live ones).
pub fn live_slots(flags: &[u32], mask: u32) -> Vec<usize> {
    if mask == 0 { return Vec::new(); }
    (0..flags.len()).filter(|&i| mask & !flags[i] == 0).collect()
}

/// A pool of the game's: how big each item is, and where its live items are.
pub struct Pool {
    pub stride: usize,
    pub items: Vec<usize>,
}

/// The pool whose pointer is in the global at `global` (an rva), with the layout of the ped and vehicle pools.
pub fn pool(base: usize, global: u32) -> Option<Pool> {
    let pool = rd_u64(base + global as usize).map(|p| p as usize).filter(|&p| p != 0)?;
    let stride = rd_u32(pool + POOL_STRIDE)? as usize;
    Some(Pool { stride, items: live(base, global) })
}

fn live(base: usize, global: u32) -> Vec<usize> {
    let Some(pool) = rd_u64(base + global as usize).map(|p| p as usize).filter(|&p| p != 0) else { return Vec::new() };
    let (Some(storage), Some(stride), Some(cap), Some(flags), Some(mask)) =
        (rd_u64(pool + POOL_STORAGE), rd_u32(pool + POOL_STRIDE), rd_u32(pool + POOL_CAPACITY), rd_u64(pool + POOL_FLAGS), rd_u32(pool + POOL_LIVE_MASK))
    else {
        return Vec::new();
    };
    let cap = (cap as usize).min(8192);
    if storage == 0 || stride == 0 || flags == 0 {
        return Vec::new();
    }
    let Some(f) = rd_bytes(flags as usize, 4 * cap) else { return Vec::new() };
    let flags: Vec<u32> = f.as_chunks::<4>().0.iter().map(|c| u32::from_le_bytes(*c)).collect();
    live_slots(&flags, mask).into_iter().map(|i| storage as usize + stride as usize * i).collect()
}

/// Every live ped (the player too).
pub fn peds(base: usize) -> Vec<usize> {
    live(base, PED_POOL)
}

/// Every live vehicle.
pub fn vehicles(base: usize) -> Vec<usize> {
    live(base, VEHICLE_POOL)
}

/// A position as the entity holds it: x, y, z, then x and y's 32 m cells.
pub fn decode_position(b: &[u8]) -> [f32; 3] {
    let f = |i: usize| f32::from_le_bytes([b[i], b[i + 1], b[i + 2], b[i + 3]]);
    let cell = |i: usize| f32::from(i16::from_le_bytes([b[i], b[i + 1]]));
    [f(0) + 32.0 * cell(12), f(4) + 32.0 * cell(14), f(8)]
}

/// Where an entity is in the world.
pub fn position(ent: usize) -> Option<[f32; 3]> {
    let p = decode_position(&rd_bytes(ent + POSITION, 16)?);
    p.iter().all(|v| v.is_finite()).then_some(p)
}

pub fn dist2(a: [f32; 3], b: [f32; 3]) -> f32 {
    (a[0] - b[0]).powi(2) + (a[1] - b[1]).powi(2) + (a[2] - b[2]).powi(2)
}

/// The entity's id in its pool (what the game's `*_FROM_ID` functions take).
pub fn entity_id(ent: usize) -> u32 {
    rd_u32(ent + ENTITY_ID).unwrap_or(0x1_FFFF)
}

/// The 16-byte script handle of an entity (the two cells natives take).
pub fn handle(base: usize, ent: usize) -> Option<[u64; 2]> {
    let mut h = [0u64; 2];
    // SAFETY (the caller's): ENTITY_TO_SCRIPT_HANDLE was checked with `broken`.
    let f: extern "C" fn(usize, *mut [u64; 2], i32) = unsafe { std::mem::transmute(base + ENTITY_TO_SCRIPT_HANDLE.rva as usize) };
    f(ent, &mut h, 2);
    (h[0] != 0).then_some(h)
}

/// Whether the entity is one of the game's ambient ones (not a mission's, not the player's).
pub fn ambient(base: usize, ent: usize) -> bool {
    let population = rd_u32(ent + POPULATION).map_or(0, |p| (p >> 18) & 0xF);
    // SAFETY (the caller's): ENTITY_SCRIPT_OWNER was checked with `broken`.
    let owner: extern "C" fn(usize) -> usize = unsafe { std::mem::transmute(base + ENTITY_SCRIPT_OWNER.rva as usize) };
    (1..=5).contains(&population) && owner(ent) == 0
}

/// The game's name hash (Jenkins one-at-a-time on the lowercase name).
pub fn joaat(s: &str) -> u32 {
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

pub const WEATHER_INDEX: Site = Site {
    name: "WEATHER_INDEX",
    rva: 0x01CD_5210,
    bytes: &[0x8b, 0x05, 0xbe, 0x0c, 0xe7, 0x08, 0x48, 0x85, 0xc0, 0x74, 0x1d, 0x48, 0x8b, 0x15, 0xb6, 0x0c, 0xe7, 0x08, 0x45, 0x31, 0xc0, 0x42, 0x39, 0x0c],
};
pub const WEATHER_RESET_FORCED: Site = Site {
    name: "WEATHER_RESET_FORCED",
    rva: 0x0237_0E20,
    bytes: &[0x31, 0xc0, 0x89, 0x05, 0x98, 0x53, 0x7d, 0x08, 0xc6, 0x05, 0x97, 0x53, 0x7d, 0x08, 0x00, 0x84, 0xc9, 0x75, 0x06, 0x8b, 0x05, 0x8f, 0x53, 0x7d],
};
pub const WEATHER_SET_NOW_PERSIST: Site = Site {
    name: "WEATHER_SET_NOW_PERSIST",
    rva: 0x0237_1E60,
    bytes: &[0x56, 0x57, 0x48, 0x83, 0xec, 0x28, 0x39, 0x0d, 0x14, 0x40, 0x7d, 0x08, 0x76, 0x4f, 0x89, 0xd6, 0x89, 0xcf, 0xe8, 0xc9, 0xea, 0xff, 0xff, 0x89],
};
pub const WEATHER_SITES: &[Site] = &[WEATHER_INDEX, WEATHER_RESET_FORCED, WEATHER_SET_NOW_PERSIST];

/// Sets the weather `hash` (joaat of FOGGY, OVERCAST, RAIN, THUNDER...) and keeps it, as the trainer's weather page
/// does (the game's own weather changes are held off). False when the game has no such weather.
pub fn hold_weather(base: usize, hash: u32) -> bool {
    // SAFETY (the caller's): WEATHER_SITES were checked with `site::matches`.
    let index: extern "C" fn(u32) -> i32 = unsafe { std::mem::transmute(base + WEATHER_INDEX.rva as usize) };
    let reset: extern "C" fn(u8) = unsafe { std::mem::transmute(base + WEATHER_RESET_FORCED.rva as usize) };
    let persist: extern "C" fn(u32, u8) = unsafe { std::mem::transmute(base + WEATHER_SET_NOW_PERSIST.rva as usize) };
    let idx = index(hash);
    if idx < 0 {
        return false;
    }
    reset(1);
    persist(idx as u32, 0);
    true
}
