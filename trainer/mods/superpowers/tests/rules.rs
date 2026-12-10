//! Julia's Trainer Mod Loader, by edupode: the superpowers mod's rules (no game needed).

use superpowers::rules::{Config, cam_dir, from_cells, push, within};
use vi_mod_kit::Ini;
use vi_mod_kit::vi_game::native::vcells;

fn close(a: [f32; 3], b: [f32; 3]) -> bool {
    (0..3).all(|i| (a[i] - b[i]).abs() < 1e-4)
}

#[test]
fn the_camera_looks_north_at_rest_and_turns_left_with_yaw() {
    assert!(close(cam_dir([0.0, 0.0, 0.0]), [0.0, 1.0, 0.0]), "no pitch, no yaw: +y");
    assert!(close(cam_dir([0.0, 0.0, 90.0]), [-1.0, 0.0, 0.0]), "yaw 90: -x, as the game turns");
    assert!(close(cam_dir([90.0, 0.0, 0.0]), [0.0, 0.0, 1.0]), "pitch 90: straight up");
    let d = cam_dir([-30.0, 0.0, 45.0]);
    assert!(((d[0] * d[0] + d[1] * d[1] + d[2] * d[2]).sqrt() - 1.0).abs() < 1e-4, "always one metre long");
    assert!(d[2] < 0.0, "pitch down looks down");
}

#[test]
fn a_returned_vector_reads_back_from_its_two_cells() {
    let v = [12.5, -3.25, 40.0];
    assert!(close(from_cells(vcells(v)), v));
}

#[test]
fn a_push_goes_away_from_the_player_and_lifts() {
    let f = push([0.0, 0.0, 0.0], [3.0, 4.0, 0.0], 10.0);
    assert!(close(f, [6.0, 8.0, 5.0]), "10 along the ground away from the player, and half of it up");
    let up = push([1.0, 1.0, 0.0], [1.0, 1.0, 2.0], 10.0);
    assert!(close(up, [0.0, 0.0, 10.0]), "right on top: straight up");
}

#[test]
fn only_what_is_inside_the_radius_and_not_the_player_is_hit() {
    let me = [0.0, 0.0, 0.0];
    assert!(within(me, [5.0, 0.0, 0.0], 10.0));
    assert!(!within(me, [11.0, 0.0, 0.0], 10.0));
    assert!(!within(me, [0.2, 0.0, 0.0], 10.0), "the player's own spot is skipped");
}

#[test]
fn the_ini_sets_keys_and_strengths_within_bounds() {
    let c = Config::from_ini(&Ini::parse(""));
    assert_eq!((c.laser_key, c.smash_key, c.fly_key), (0x58, 0x5A, 0x47), "X, Z and G by default");
    assert!(c.invincible);
    assert_eq!(c.laser_weapon, "weaponspec_sniper_heavy_default");
    let c = Config::from_ini(&Ini::parse("laser_key = MOUSE3\nsmash_radius = 500\nfly_speed = 0\ninvincible = off\n"));
    assert_eq!(c.laser_key, 0x04);
    assert_eq!(c.smash_radius, 40.0, "the radius is at most 40 m");
    assert_eq!(c.fly_speed, 5.0, "flight is at least 5 m/s");
    assert!(!c.invincible);
    let bad = Config::from_ini(&Ini::parse("smash_key = NOPE\n"));
    assert_eq!(bad.smash_key, 0x5A, "an unknown key keeps the default");
}
