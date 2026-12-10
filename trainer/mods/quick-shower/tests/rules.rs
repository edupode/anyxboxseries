//! Julia's Trainer Mod Loader, by edupode: the quick shower mod's rules (no game needed).

use quick_shower::rules::{ARG_CELLS, Config, SHOWER, enough_cells, shorten};
use vi_mod_kit::Ini;

#[test]
fn the_shower_is_the_games_hash_of_its_name() {
    assert_eq!(SHOWER, 0xE726_79D5);
    assert_eq!(SHOWER, vi_mod_kit::vi_game::world::joaat("shower"));
}

#[test]
fn only_a_shower_is_touched() {
    let cells = [0x1234, 8000, 3, 0];
    assert_eq!(shorten(cells, 0.1), None);
}

#[test]
fn durations_beside_the_name_are_cut() {
    let cells = [u64::from(SHOWER), 12_000, 3, 1];
    let (out, cut) = shorten(cells, 0.1).unwrap();
    assert_eq!(out, [u64::from(SHOWER), 1200, 3, 1]);
    assert_eq!(cut, vec![1]);
}

#[test]
fn a_cut_duration_is_never_below_a_quarter_second() {
    let (out, _) = shorten([7, 600, u64::from(SHOWER), 0], 0.1).unwrap();
    assert_eq!(out[1], 250);
}

#[test]
fn small_numbers_and_huge_ones_are_not_durations() {
    let (out, cut) = shorten([u64::from(SHOWER), 499, 600_001, 0xFFFF_FFFF], 0.1).unwrap();
    assert_eq!(out, [u64::from(SHOWER), 499, 600_001, 0xFFFF_FFFF]);
    assert!(cut.is_empty());
}

#[test]
fn the_ini_sets_the_speed() {
    assert_eq!(Config::from_ini(&Ini::parse("")).speed, 0.15);
    assert_eq!(Config::from_ini(&Ini::parse("speed = 0.5")).speed, 0.5);
    assert_eq!(Config::from_ini(&Ini::parse("speed = 0")).speed, 0.05, "never instant");
    assert_eq!(Config::from_ini(&Ini::parse("speed = 3")).speed, 1.0);
}

#[test]
fn only_a_call_with_all_six_cells_is_read() {
    assert_eq!(ARG_CELLS, 6, "four numbers and the ped's two cells");
    assert!(enough_cells(6));
    assert!(enough_cells(7));
    assert!(!enough_cells(5), "a shorter call is never read past its end");
    assert!(!enough_cells(0));
    assert!(!enough_cells(-1), "a negative count is the VM asking for the hash");
}
