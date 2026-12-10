//! Julia's Trainer Mod Loader, by edupode: the doors mod's rules (no game needed).

use std::sync::atomic::{AtomicU32, Ordering};

use doors::rules::{BLOCKED, LOCKED, Config, half_to_f32, is_door_record, looks_like_a_door, unlock, unlock_in_place};
use vi_mod_kit::Ini;

#[test]
fn unlocking_clears_the_lock_bit_only() {
    assert_eq!(unlock(LOCKED | 0x40, false), 0x40);
    assert_eq!(unlock(0x40, false), 0x40);
    assert_eq!(unlock(LOCKED | BLOCKED | 0x40, false), BLOCKED | 0x40, "blocked doors stay blocked unless forced");
}

#[test]
fn forcing_also_clears_the_blocks() {
    assert_eq!(unlock(LOCKED | BLOCKED | 0x40, true), 0x40);
    assert_eq!(BLOCKED, 0x0038_0000);
}

#[test]
fn half_floats_decode() {
    assert_eq!(half_to_f32(0x0000), 0.0);
    assert_eq!(half_to_f32(0x3C00), 1.0);
    assert_eq!(half_to_f32(0xBC00), -1.0);
    assert_eq!(half_to_f32(0x3800), 0.5);
    assert!(half_to_f32(0x7C00).is_infinite());
    assert!(half_to_f32(0x7E00).is_nan());
}

#[test]
fn a_door_record_has_an_open_ratio_between_minus_one_and_one() {
    assert!(looks_like_a_door(0x0000));
    assert!(looks_like_a_door(0xBC00));
    assert!(looks_like_a_door(0x3A00));
    assert!(!looks_like_a_door(0x4400), "4.0 is no ratio");
    assert!(!looks_like_a_door(0x7E00), "NaN is no ratio");
}

#[test]
fn the_ini_says_whether_to_force() {
    assert!(!Config::from_ini(&Ini::parse("")).force);
    assert!(Config::from_ini(&Ini::parse("force = on")).force);
    assert_eq!(Config::from_ini(&Ini::parse("")).every_ms, 250);
    assert_eq!(Config::from_ini(&Ini::parse("every_ms = 5")).every_ms, 50, "not faster than 50 ms");
}

#[test]
fn a_door_record_needs_every_ratio_plausible_and_an_entity() {
    let half = 0x3800u16; // 0.5
    assert!(is_door_record(half, 0, half, 7));
    assert!(!is_door_record(half, 0x7C00, half, 7), "an infinite target ratio is not a door's");
    assert!(!is_door_record(half, half, 0x4400, 7), "a target ratio of 4 is not a door's");
    assert!(!is_door_record(0x4400, half, half, 7), "an open ratio of 4 is not a door's");
    assert!(!is_door_record(half, half, half, 0), "a record with no map entity is left alone");
}

#[test]
fn unlocking_in_place_clears_only_the_lock_and_says_whether_it_did() {
    let cell = AtomicU32::new(LOCKED | 0x40);
    assert!(unlock_in_place(&cell, false));
    assert_eq!(cell.load(Ordering::SeqCst), 0x40);
    assert!(!unlock_in_place(&cell, false), "an open door is not written again");
    let blocked = AtomicU32::new(LOCKED | BLOCKED);
    assert!(unlock_in_place(&blocked, true));
    assert_eq!(blocked.load(Ordering::SeqCst), 0);
}
