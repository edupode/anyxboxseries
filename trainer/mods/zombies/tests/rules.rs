//! Julia's Trainer Mod Loader, by edupode: the zombies mod's rules (no game needed).

use vi_mod_kit::Ini;
use zombies::rules::{ALWAYS_FIGHT, FIGHT_ARMED_WHEN_UNARMED, Config, Player, alerted, car_damage, gives_up, noise_radius};

#[test]
fn combat_attributes_match_gta_vi_not_gta_v() {
    assert_eq!(ALWAYS_FIGHT, 7);
    assert_eq!(FIGHT_ARMED_WHEN_UNARMED, 23);
}

#[test]
fn the_defaults_are_the_readmes() {
    let c = Config::from_ini(&Ini::parse(""));
    assert_eq!(c.weather, None, "no weather is forced until a supported name is configured");
    assert!(c.blackout && !c.broken_cars);
    assert!(Config::from_ini(&Ini::parse("broken_cars=on")).broken_cars);
    assert!(!zombies::natives::ALL.iter().any(|n| n.name == "SET_VEHICLE_UNDRIVEABLE"));
    assert_eq!(c.shamble, 0.7);
    assert_eq!(c.sight, 6.0);
    assert_eq!(c.traffic, 0.25);
    assert_eq!(c.horn_input.as_deref(), Some("INPUT_VEH_HORN"));
    assert_eq!(c.blood, vec!["BigHitByVehicle", "SCR_Torture", "Explosion_Med"]);
}

#[test]
fn the_ini_changes_them() {
    let c = Config::from_ini(&Ini::parse("weather = none\nshamble = 2\nblood = A,  B\nhearing = 0.5\ntraffic = 9"));
    assert_eq!(c.weather, None);
    assert_eq!(c.shamble, 1.0, "shamble is kept between 0.3 and 1");
    assert_eq!(c.blood, vec!["A", "B"]);
    assert_eq!(c.hearing, 0.5);
    assert_eq!(c.traffic, 1.0, "traffic is kept between 0 and 1");
}

#[test]
fn noise_grows_with_what_the_player_does() {
    let c = Config::from_ini(&Ini::parse(""));
    let still = Player { speed: 0.0, running: false, sprinting: false, shooting: false, in_vehicle: false, horn: false };
    assert_eq!(noise_radius(&still, &c), 4.0);
    assert_eq!(noise_radius(&Player { running: true, ..still }, &c), 12.0);
    assert_eq!(noise_radius(&Player { sprinting: true, running: true, ..still }, &c), 20.0);
    assert_eq!(noise_radius(&Player { shooting: true, sprinting: true, ..still }, &c), 60.0);
    assert_eq!(noise_radius(&Player { in_vehicle: true, speed: 10.0, ..still }, &c), 25.0);
    assert_eq!(noise_radius(&Player { in_vehicle: true, speed: 90.0, ..still }, &c), 50.0);
    assert_eq!(noise_radius(&Player { in_vehicle: true, horn: true, ..still }, &c), 40.0, "the horn carries");
    let quiet = Config::from_ini(&Ini::parse("hearing = 0.5"));
    assert_eq!(noise_radius(&Player { running: true, ..still }, &quiet), 6.0);
}

#[test]
fn a_zombie_notices_inside_the_noise_or_the_sight() {
    let c = Config::from_ini(&Ini::parse(""));
    assert!(alerted(5.0, 4.0, &c), "inside sight");
    assert!(!alerted(10.0, 4.0, &c), "quiet and far");
    assert!(alerted(10.0, 12.0, &c), "heard running");
}

#[test]
fn an_alerted_zombie_gives_up_far_away() {
    assert!(!gives_up(79.0));
    assert!(gives_up(81.0));
}

#[test]
fn every_car_breaks_its_own_way_and_always_the_same() {
    let a = car_damage(0x1234);
    assert_eq!(a, car_damage(0x1234));
    assert!(a.doors.iter().all(|&d| d < 6) && !a.doors.is_empty() && a.doors.len() <= 2);
    assert!(a.tyre < 4);
    let many: std::collections::HashSet<_> = (0..64u32).map(|i| car_damage(i * 7919).doors).collect();
    assert!(many.len() > 4, "cars differ");
}
