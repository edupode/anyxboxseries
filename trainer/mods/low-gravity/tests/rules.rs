//! Julia's Trainer Mod Loader, by edupode: low gravity's level names.

use low_gravity::level;

#[test]
fn level_names_map_to_the_games_gravity_levels() {
    assert_eq!(level("moon"), 1);
    assert_eq!(level("LOW"), 2);
    assert_eq!(level("none"), 3);
    assert_eq!(level("anything else"), 1);
}
