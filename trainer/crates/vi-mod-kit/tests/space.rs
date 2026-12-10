//! Julia's Trainer Mod Loader, by edupode: the kit's geometry for mods (no game needed).

use vi_mod_kit::Ini;
use vi_mod_kit::keys::from_ini;
use vi_mod_kit::space::{cam_dir, in_sight, nearest, toward, within};

fn close(a: [f32; 3], b: [f32; 3]) -> bool {
    a.iter().zip(b).all(|(x, y)| (x - y).abs() < 1e-4)
}

#[test]
fn the_camera_looks_north_at_yaw_zero_and_up_at_pitch_ninety() {
    assert!(close(cam_dir([0.0, 0.0, 0.0]), [0.0, 1.0, 0.0]));
    assert!(close(cam_dir([90.0, 0.0, 0.0]), [0.0, 0.0, 1.0]));
    assert!(close(cam_dir([0.0, 0.0, 90.0]), [-1.0, 0.0, 0.0]));
}

#[test]
fn within_leaves_out_what_stands_on_the_spot_and_what_is_too_far() {
    let o = [0.0; 3];
    assert!(within(o, [3.0, 0.0, 0.0], 5.0));
    assert!(!within(o, [6.0, 0.0, 0.0], 5.0));
    assert!(!within(o, [0.1, 0.0, 0.0], 5.0));
}

#[test]
fn nearest_picks_the_closest_within_reach() {
    let pts = [[10.0, 0.0, 0.0], [2.0, 0.0, 0.0], [0.0, 30.0, 0.0]];
    assert_eq!(nearest([0.0; 3], &pts, 20.0), Some(1));
    assert_eq!(nearest([0.0; 3], &pts, 1.5), None);
    assert_eq!(nearest([0.0; 3], &[], 20.0), None);
}

#[test]
fn in_sight_picks_what_the_camera_points_at() {
    let cam = [0.0; 3];
    let dir = [0.0, 1.0, 0.0];
    // Ahead and slightly off, ahead and far off to the side, behind.
    let pts = [[0.5, 20.0, 0.0], [15.0, 10.0, 0.0], [0.0, -5.0, 0.0]];
    assert_eq!(in_sight(cam, dir, &pts, 50.0, 10.0), Some(0));
    assert_eq!(in_sight(cam, dir, &pts, 10.0, 10.0), None);
    assert_eq!(in_sight(cam, dir, &pts[1..], 50.0, 10.0), None);
}

#[test]
fn toward_heads_for_the_target_and_never_faster_than_the_cap() {
    let v = toward([0.0; 3], [0.0, 2.0, 0.0], 5.0, 100.0);
    assert!(close(v, [0.0, 10.0, 0.0]));
    let v = toward([0.0; 3], [0.0, 100.0, 0.0], 5.0, 20.0);
    assert!(close(v, [0.0, 20.0, 0.0]));
}

#[test]
fn a_key_comes_from_the_ini_or_its_default() {
    let ini = Ini::parse("grab = T\nbad = nothing\n");
    assert_eq!(from_ini(&ini, "grab", 0x47), 0x54);
    assert_eq!(from_ini(&ini, "bad", 0x47), 0x47);
    assert_eq!(from_ini(&ini, "absent", 0x47), 0x47);
}
