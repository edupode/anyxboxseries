//! Julia's Trainer Mod Loader, by edupode: the checks of the mod kit.

use vi_mod_kit::{Ini, claim, mutex_name, valid_id};

#[test]
fn ini_reads_switches_numbers_and_skips_comments() {
    let ini = Ini::parse("a=1\n# x\n b = on \nname = Lucia\n; y\n");
    assert!(ini.get_bool("b", false));
    assert_eq!(ini.get_f32("a", 0.0), 1.0);
    assert_eq!(ini.get_str("name", "?"), "Lucia");
    assert_eq!(ini.get_f32("missing", 2.5), 2.5);
    assert!(!ini.get_bool("x", false));
}

#[test]
fn ini_bools_take_the_usual_words() {
    let ini = Ini::parse("a=off\nb=TRUE\nc=0\nd=yes\ne=what");
    assert!(!ini.get_bool("a", true));
    assert!(ini.get_bool("b", false));
    assert!(!ini.get_bool("c", true));
    assert!(ini.get_bool("d", false));
    assert!(ini.get_bool("e", true), "an unknown word keeps the default");
}

#[test]
fn ids_are_short_lowercase_words() {
    assert!(valid_id("quick-shower"));
    assert!(valid_id("doors"));
    assert!(!valid_id("../x"));
    assert!(!valid_id("Doors"));
    assert!(!valid_id(""));
    assert!(!valid_id(&"a".repeat(41)));
}

#[test]
fn the_mutex_is_named_by_mod_and_process() {
    assert_eq!(mutex_name("doors", 7), r"Local\XboxGameTrainerMod-doors-7");
}

#[test]
fn a_mod_is_claimed_once_per_process() {
    let pid = std::process::id();
    assert!(claim("kit-test", pid));
    assert!(!claim("kit-test", pid));
    assert!(claim("kit-other", pid));
}

fn start(_: &vi_mod_kit::Ctx) {}
fn tick(_: &vi_mod_kit::Ctx, _: u64) {}
vi_mod_kit::declare_mod!(vi_mod_kit::ModInfo { id: "kit-macro", version: "0.0.0", start, tick });

#[test]
fn the_engine_entry_says_no_to_a_missing_table() {
    // SAFETY: null is allowed; it is answered with 1.
    assert_eq!(unsafe { victory_mod_init(std::ptr::null()) }, 1);
}

#[test]
fn settings_accept_the_inline_comments_in_the_mod_guides() {
    let ini = Ini::parse("force = on  ; optional\nevery_ms = 80 ; delay\nweather = none ; keep");
    assert!(ini.get_bool("force", false));
    assert_eq!(ini.get_f32("every_ms", 250.0), 80.0);
    assert_eq!(ini.get_str("weather", ""), "none");
}
