//! The zombies mod's rules, apart from the game: its settings, how far the player is heard, when a zombie notices
//! and gives up, and how each car is broken.

use vi_mod_kit::Ini;

/// GTA VI 1.0.2.1 combat-behaviour flags. GTA V's numeric ids do not carry over.
pub const ALWAYS_FIGHT: u64 = 7;
pub const FIGHT_ARMED_WHEN_UNARMED: u64 = 23;

#[derive(Clone, Debug)]
pub struct Config {
    /// The weather held (None: left alone).
    pub weather: Option<String>,
    pub blackout: bool,
    pub timecycle: Option<String>,
    pub timecycle_strength: f32,
    /// How fast zombies walk (0.3 to 1).
    pub shamble: f32,
    /// Multiplies every noise radius.
    pub hearing: f32,
    /// Metres: closer than this a zombie notices the player whatever they do.
    pub sight: f32,
    pub broken_cars: bool,
    /// Share of the cars that break (0 to 1).
    pub broken_share: f32,
    /// New traffic (0 to 1).
    pub traffic: f32,
    /// Blood damage packs put on each zombie.
    pub blood: Vec<String>,
    /// The input action read as the horn (its name; the game takes its hash).
    pub horn_input: Option<String>,
}

impl Config {
    pub fn from_ini(ini: &Ini) -> Config {
        let opt = |k: &str, d: &str| {
            let v = ini.get_str(k, d).trim().to_string();
            (!v.is_empty() && !v.eq_ignore_ascii_case("none")).then_some(v)
        };
        Config {
            weather: opt("weather", "none"),
            blackout: ini.get_bool("blackout", true),
            timecycle: opt("timecycle", ""),
            timecycle_strength: ini.get_f32("timecycle_strength", 0.8).clamp(0.0, 1.0),
            shamble: ini.get_f32("shamble", 0.7).clamp(0.3, 1.0),
            hearing: ini.get_f32("hearing", 1.0).clamp(0.1, 5.0),
            sight: ini.get_f32("sight", 6.0).clamp(0.0, 50.0),
            broken_cars: ini.get_bool("broken_cars", false),
            broken_share: ini.get_f32("broken_share", 0.8).clamp(0.0, 1.0),
            traffic: ini.get_f32("traffic", 0.25).clamp(0.0, 1.0),
            blood: ini
                .get_str("blood", "BigHitByVehicle, SCR_Torture, Explosion_Med")
                .split(',')
                .map(str::trim)
                .filter(|s| !s.is_empty())
                .map(str::to_string)
                .collect(),
            horn_input: opt("horn_input", "INPUT_VEH_HORN"),
        }
    }
}

/// What the player is doing, as the game tells it.
#[derive(Clone, Copy, Debug)]
pub struct Player {
    /// m/s
    pub speed: f32,
    pub running: bool,
    pub sprinting: bool,
    pub shooting: bool,
    pub in_vehicle: bool,
    pub horn: bool,
}

/// How far away the player is heard, in metres.
pub fn noise_radius(p: &Player, c: &Config) -> f32 {
    let r = if p.shooting {
        60.0
    } else if p.in_vehicle && p.horn {
        40.0
    } else if p.in_vehicle {
        (10.0 + 1.5 * p.speed.max(0.0)).min(50.0)
    } else if p.sprinting {
        20.0
    } else if p.running {
        12.0
    } else {
        4.0
    };
    r * c.hearing
}

/// Whether a zombie `distance` metres away notices a player heard to `noise` metres.
pub fn alerted(distance: f32, noise: f32, c: &Config) -> bool {
    distance <= c.sight || distance <= noise
}

/// Whether an alerted zombie `distance` metres away lets the player go.
pub fn gives_up(distance: f32) -> bool {
    distance > 80.0
}

/// How a car is broken: the doors that come off, the tyre that bursts, and its roll (0 to 99) against the share.
#[derive(Clone, Debug, PartialEq, Eq, Hash)]
pub struct CarDamage {
    pub doors: Vec<u32>,
    pub tyre: u32,
    pub roll: u32,
}

/// The same car (by its entity id) always breaks the same way.
pub fn car_damage(id: u32) -> CarDamage {
    let mut x = u64::from(id).wrapping_add(0x9E37_79B9_7F4A_7C15);
    let mut next = || {
        x = x.wrapping_add(0x9E37_79B9_7F4A_7C15);
        let mut z = x;
        z = (z ^ (z >> 30)).wrapping_mul(0xBF58_476D_1CE4_E5B9);
        z = (z ^ (z >> 27)).wrapping_mul(0x94D0_49BB_1331_11EB);
        (z ^ (z >> 31)) as u32
    };
    let first = next() % 6;
    let mut doors = vec![first];
    if next() % 2 == 0 {
        let second = (first + 1 + next() % 5) % 6;
        doors.push(second);
    }
    CarDamage { doors, tyre: next() % 4, roll: next() % 100 }
}
