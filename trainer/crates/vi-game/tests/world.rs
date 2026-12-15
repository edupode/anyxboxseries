//! Julia's Trainer Mod Loader, by edupode: the checks of the world helpers (pools, positions, hashes).

use vi_game::world;

#[test]
fn a_position_adds_its_32_metre_cells() {
    let mut b = [0u8; 16];
    b[0..4].copy_from_slice(&1.5f32.to_le_bytes());
    b[4..8].copy_from_slice(&(-2.0f32).to_le_bytes());
    b[8..12].copy_from_slice(&30.0f32.to_le_bytes());
    b[12..14].copy_from_slice(&3i16.to_le_bytes());
    b[14..16].copy_from_slice(&(-1i16).to_le_bytes());
    assert_eq!(world::decode_position(&b), [97.5, -34.0, 30.0]);
}

#[test]
fn live_slots_are_those_with_every_bit_of_the_mask() {
    let flags = [0b111, 0b001, 0, 0b110, 0b111];
    assert!(world::live_slots(&flags, 0).is_empty());
    assert_eq!(world::live_slots(&flags, 0b110), vec![0, 3, 4]);
}

#[test]
fn distances_are_squared() {
    assert_eq!(world::dist2([0.0, 0.0, 0.0], [3.0, 4.0, 0.0]), 25.0);
}

#[test]
fn joaat_matches_the_games_weather_hashes() {
    assert_eq!(world::joaat("FOGGY"), 0xAE73_7644);
    assert_eq!(world::joaat("overcast"), 0xBB89_8D2D);
}
