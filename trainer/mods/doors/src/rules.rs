//! The doors mod's rules, apart from the game: which bits of a door record's flags lock it, and which records are
//! doors at all.

use std::sync::atomic::{AtomicU32, Ordering};

use vi_mod_kit::Ini;

/// The record's flags bit that lets a door close but not open (`DOOR_CAN_MOVE` tests it).
pub const LOCKED: u32 = 0x1;
/// Bits that stop a door moving at all (0x80000, 0x100000 and 0x200000 in `DOOR_CAN_MOVE`).
pub const BLOCKED: u32 = 0x0038_0000;

#[derive(Clone, Debug)]
pub struct Config {
    /// Also clear the blocks (doors a mission holds shut).
    pub force: bool,
    pub every_ms: u64,
}

impl Config {
    pub fn from_ini(ini: &Ini) -> Config {
        Config { force: ini.get_bool("force", false), every_ms: ini.get_f32("every_ms", 250.0).clamp(50.0, 5000.0) as u64 }
    }
}

/// The flags with the lock (and, forced, the blocks) taken off.
pub fn unlock(flags: u32, force: bool) -> u32 {
    let mut f = flags & !LOCKED;
    if force {
        f &= !BLOCKED;
    }
    f
}

/// IEEE half precision to f32 (the record keeps its open ratio as a half).
pub fn half_to_f32(h: u16) -> f32 {
    let sign = if h & 0x8000 != 0 { -1.0 } else { 1.0 };
    let exp = (h >> 10) & 0x1F;
    let frac = f32::from(h & 0x3FF);
    match exp {
        0 => sign * frac * 2f32.powi(-24),
        0x1F if frac == 0.0 => sign * f32::INFINITY,
        0x1F => f32::NAN,
        e => sign * (1.0 + frac / 1024.0) * 2f32.powi(i32::from(e) - 15),
    }
}

/// Whether the half at a record's open ratio is one (between -1 and 1): records that are not doors are left alone.
pub fn looks_like_a_door(ratio: u16) -> bool {
    let r = half_to_f32(ratio);
    r.is_finite() && (-1.0..=1.0).contains(&r)
}

/// Whether a live record of the door pool reads as a door: its open ratio and both target ratios plausible halves,
/// and a map entity behind it. Anything else is left alone.
pub fn is_door_record(ratio: u16, target_a: u16, target_b: u16, entity_id: u32) -> bool {
    entity_id != 0 && looks_like_a_door(ratio) && looks_like_a_door(target_a) && looks_like_a_door(target_b)
}

/// Takes the lock (and, forced, the blocks) off a record's flags in one atomic step, so a game thread changing other
/// bits at the same moment does not lose its change. True when it wrote.
pub fn unlock_in_place(flags: &AtomicU32, force: bool) -> bool {
    let mut cur = flags.load(Ordering::Acquire);
    loop {
        let open = unlock(cur, force);
        if open == cur {
            return false;
        }
        match flags.compare_exchange_weak(cur, open, Ordering::AcqRel, Ordering::Acquire) {
            Ok(_) => return true,
            Err(now) => cur = now,
        }
    }
}
