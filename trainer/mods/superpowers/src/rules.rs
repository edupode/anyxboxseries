//! The superpowers mod's rules, apart from the game: its settings, where the camera looks, how hard the shockwave
//! pushes, and what it reaches.

use vi_mod_kit::Ini;
use vi_mod_kit::keys::vk_from_name;

#[derive(Clone, Debug)]
pub struct Config {
    /// Held: the eye laser fires where the camera looks.
    pub laser_key: u16,
    /// Pressed: a shockwave throws the people and cars around.
    pub smash_key: u16,
    /// Pressed: flight on or off (W flies where the camera looks, SHIFT faster).
    pub fly_key: u16,
    pub invincible: bool,
    /// The weapon whose bullets make the laser (a name of the game's weapons).
    pub laser_weapon: String,
    pub laser_damage: u32,
    pub laser_range: f32,
    pub smash_radius: f32,
    pub smash_force: f32,
    pub fly_speed: f32,
}

fn key(ini: &Ini, name: &str, default: u16) -> u16 {
    vk_from_name(ini.get_str(name, "")).unwrap_or(default)
}

impl Config {
    pub fn from_ini(ini: &Ini) -> Config {
        Config {
            laser_key: key(ini, "laser_key", 0x58),
            smash_key: key(ini, "smash_key", 0x5A),
            fly_key: key(ini, "fly_key", 0x47),
            invincible: ini.get_bool("invincible", true),
            laser_weapon: ini.get_str("laser_weapon", "weaponspec_sniper_heavy_default").to_string(),
            laser_damage: ini.get_f32("laser_damage", 250.0).clamp(1.0, 10_000.0) as u32,
            laser_range: ini.get_f32("laser_range", 150.0).clamp(10.0, 500.0),
            smash_radius: ini.get_f32("smash_radius", 15.0).clamp(2.0, 40.0),
            smash_force: ini.get_f32("smash_force", 40.0).clamp(1.0, 200.0),
            fly_speed: ini.get_f32("fly_speed", 30.0).clamp(5.0, 150.0),
        }
    }
}

/// The unit vector the camera looks along, from its rotation in degrees (pitch, roll, yaw), as the game turns it.
pub fn cam_dir(rot: [f32; 3]) -> [f32; 3] {
    let (p, y) = (rot[0].to_radians(), rot[2].to_radians());
    [-y.sin() * p.cos(), y.cos() * p.cos(), p.sin()]
}

/// A vector a native returned in two cells (the kit's).
pub use vi_mod_kit::natives::from_cells;

/// The force that throws something at `to` away from the player at `from`: `force` along the ground, half of it up;
/// straight up when it stands right on the player.
pub fn push(from: [f32; 3], to: [f32; 3], force: f32) -> [f32; 3] {
    let (dx, dy) = (to[0] - from[0], to[1] - from[1]);
    let len = (dx * dx + dy * dy).sqrt();
    if len < 0.01 {
        return [0.0, 0.0, force];
    }
    [dx / len * force, dy / len * force, force * 0.5]
}

/// Whether `to` is inside the radius around `from`, but not the player's own spot (half a metre).
pub fn within(from: [f32; 3], to: [f32; 3], radius: f32) -> bool {
    let d2: f32 = (0..3).map(|i| (to[i] - from[i]) * (to[i] - from[i])).sum();
    d2 > 0.25 && d2 <= radius * radius
}
