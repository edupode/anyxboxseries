//! Doors, a mod for Julia's Trainer Mod Loader by edupode: https://github.com/edupode/Xbox-game-trainer
//! Every door the game keeps locked opens: the lock bit of every door record the game holds is taken off.
//! See README.md for how the records were found. Runs on the game's own thread (the kit's shared hook).

pub mod rules;

use std::sync::Mutex;
use std::sync::atomic::AtomicU32;

use rules::{Config, is_door_record, unlock_in_place};
use vi_mod_kit::vi_game::mem::{rd_bytes, rd_u32};
use vi_mod_kit::vi_game::site::{self, Site};
use vi_mod_kit::vi_game::world;
use vi_mod_kit::keys::held;
use vi_mod_kit::{Ctx, ModInfo, declare_mod};

declare_mod!(ModInfo { id: "doors", version: env!("CARGO_PKG_VERSION"), start, tick });

/// The global holding the pool of the game's script map-entity records (doors among them).
const RECORD_POOL: u32 = 0x07C2_2DF0;
const RECORD_FLAGS: usize = 0x34;
const RECORD_RATIO: usize = 0xEA;
const RECORD_TARGET_A: usize = 0xEE;
const RECORD_TARGET_B: usize = 0xF0;
const RECORD_ENTITY: usize = 0x2C;

/// Whether a door may move: tests the record's flags (bit 0 locked; 0x80000, 0x100000, 0x200000 blocked).
pub const DOOR_CAN_MOVE: Site = Site {
    name: "DOOR_CAN_MOVE",
    rva: 0x02C1_7F30,
    bytes: &[0x89, 0xca, 0x81, 0xe2, 0x00, 0x00, 0x28, 0x00, 0x81, 0xfa, 0x00, 0x00, 0x08, 0x00, 0x74, 0x0c, 0x89, 0xc8, 0x25, 0x01, 0x00, 0x30, 0x00],
};
/// Sets a door's open ratio: reads the ratio half at +0xEA and the flags at +0x34 of the record.
pub const DOOR_SET_RATIO: Site = Site {
    name: "DOOR_SET_RATIO",
    rva: 0x02C1_7FC0,
    bytes: &[
        0x56, 0x57, 0x55, 0x53, 0x48, 0x83, 0xec, 0x38, 0xc5, 0xf8, 0x29, 0x74, 0x24, 0x20, 0xc5, 0xf8, 0x28, 0xf1, 0x48, 0x89, 0xce, 0xc5, 0xf9, 0xc4,
        0x8e, 0xea, 0x00, 0x00, 0x00, 0x00, 0x8b, 0x49, 0x34,
    ],
};
/// Frees a record: reads the pool from RECORD_POOL (`mov rcx, [rip+...]` at +0x19).
pub const RECORD_FREE: Site = Site {
    name: "RECORD_FREE",
    rva: 0x015A_7460,
    bytes: &[
        0x56, 0x57, 0x53, 0x48, 0x83, 0xec, 0x20, 0x89, 0xd7, 0x48, 0x89, 0xce, 0xe8, 0xcf, 0x00, 0x00, 0x00, 0x85, 0xff, 0x0f, 0x84, 0xa3, 0x00, 0x00,
        0x00, 0x48, 0x8b, 0x0d, 0x70, 0xb9, 0x67, 0x06,
    ],
};
pub const SITES: &[Site] = &[DOOR_CAN_MOVE, DOOR_SET_RATIO, RECORD_FREE];

struct State {
    cfg: Config,
    next: u64,
    unlocked: u64,
    next_report: u64,
}

static STATE: Mutex<Option<State>> = Mutex::new(None);

fn start(ctx: &Ctx) {
    let cfg = Config::from_ini(&ctx.ini);
    let broken: Vec<&str> = SITES.iter().filter(|s| !site::matches(ctx.base, s)).map(|s| s.name).collect();
    ctx.log(&format!("settings: {cfg:?}"));
    if !broken.is_empty() {
        ctx.log(&format!("these game functions differ from 1.0.2.1, so doors are left alone: {broken:?}"));
        return;
    }
    *STATE.lock().unwrap_or_else(|e| e.into_inner()) = Some(State { cfg, next: 0, unlocked: 0, next_report: 30_000 });
    ctx.log("every door opens");
}

fn tick(ctx: &Ctx, now: u64) {
    let mut guard = STATE.lock().unwrap_or_else(|e| e.into_inner());
    let Some(s) = guard.as_mut() else { return };
    // A held retry also catches a lock reapplied between normal scans. Never persist this override.
    let retry = held(0x12) && held(0x4F); // Alt + O
    if !retry && now < s.next {
        return;
    }
    s.next = now + s.cfg.every_ms;
    let Some(pool) = world::pool(ctx.base, RECORD_POOL) else { return };
    // A record smaller than the fields DOOR_SET_RATIO writes is not the record this mod knows.
    if pool.stride < 0x102 {
        ctx.log(&format!("the door records are {} bytes, not the 1.0.2.1 size: doors are left alone", pool.stride));
        *guard = None;
        return;
    }
    for r in pool.items {
        let half = |at: usize| rd_bytes(r + at, 2).map(|b| u16::from_le_bytes([b[0], b[1]]));
        let (Some(ratio), Some(ta), Some(tb), Some(entity)) =
            (half(RECORD_RATIO), half(RECORD_TARGET_A), half(RECORD_TARGET_B), rd_u32(r + RECORD_ENTITY))
        else {
            continue;
        };
        if !is_door_record(ratio, ta, tb, entity) {
            continue;
        }
        let at = r + RECORD_FLAGS;
        // The flags must be readable and 4-aligned before they are touched in place.
        if !at.is_multiple_of(4) || rd_u32(at).is_none() {
            continue;
        }
        // SAFETY: the page was just read; the pool's storage stays put while the game runs (the pool is the door
        // pool: its only users in the exe are the door handle lookup, record free and the door system).
        let cell = unsafe { &*(at as *const AtomicU32) };
        if unlock_in_place(cell, s.cfg.force || retry) {
            s.unlocked += 1;
        }
    }
    if now >= s.next_report {
        s.next_report = now + 60_000;
        ctx.log(&format!("so far {} locks taken off", s.unlocked));
    }
}
