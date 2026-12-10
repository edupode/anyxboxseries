//! Julia's Trainer Mod Loader, by edupode: the kit's key names and press edges (no game needed).

use vi_mod_kit::keys::{Edge, vk_from_name};

#[test]
fn letters_digits_and_function_keys_name_their_codes() {
    assert_eq!(vk_from_name("E"), Some(0x45));
    assert_eq!(vk_from_name("e"), Some(0x45), "names are not case sensitive");
    assert_eq!(vk_from_name("7"), Some(0x37));
    assert_eq!(vk_from_name("F7"), Some(0x76));
    assert_eq!(vk_from_name("F12"), Some(0x7B));
    assert_eq!(vk_from_name("F13"), None, "only F1 to F12");
}

#[test]
fn named_keys_and_mouse_buttons() {
    assert_eq!(vk_from_name("SPACE"), Some(0x20));
    assert_eq!(vk_from_name("shift"), Some(0x10));
    assert_eq!(vk_from_name("CTRL"), Some(0x11));
    assert_eq!(vk_from_name("ALT"), Some(0x12));
    assert_eq!(vk_from_name("MOUSE1"), Some(0x01));
    assert_eq!(vk_from_name("MOUSE2"), Some(0x02));
    assert_eq!(vk_from_name("MOUSE3"), Some(0x04));
    assert_eq!(vk_from_name("NUMPAD0"), Some(0x60));
    assert_eq!(vk_from_name("NUMPAD9"), Some(0x69));
    assert_eq!(vk_from_name(" x "), Some(0x58), "spaces around are ignored");
}

#[test]
fn unknown_names_are_none() {
    assert_eq!(vk_from_name(""), None);
    assert_eq!(vk_from_name("NOPE"), None);
    assert_eq!(vk_from_name("NUMPAD10"), None);
}

#[test]
fn an_edge_fires_once_per_press() {
    let mut e = Edge::default();
    assert!(!e.pressed(false));
    assert!(e.pressed(true), "the frame it goes down");
    assert!(!e.pressed(true), "not while it stays down");
    assert!(!e.pressed(false));
    assert!(e.pressed(true), "again on the next press");
}
