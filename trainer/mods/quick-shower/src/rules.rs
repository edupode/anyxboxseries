//! The quick shower mod's rules, apart from the game: which call is the shower, and which of its numbers are
//! durations to cut.

use vi_mod_kit::Ini;

/// The game's hash of "shower", the name scripts give the task that starts one.
pub const SHOWER: u32 = 0xE726_79D5;
/// Milliseconds a cut duration keeps at least.
const SHORTEST: u64 = 250;

#[derive(Clone, Debug)]
pub struct Config {
    /// What a duration is multiplied by (0.05 to 1).
    pub speed: f32,
}

impl Config {
    pub fn from_ini(ini: &Ini) -> Config {
        Config { speed: ini.get_f32("speed", 0.15).clamp(0.05, 1.0) }
    }
}

/// A number that reads as a duration in milliseconds (half a second to ten minutes).
fn duration(v: u64) -> bool {
    (500..=600_000).contains(&v)
}

/// For the four number cells of the task call: None when it is not the shower; otherwise the cells with every
/// duration beside the name cut by `speed`, and which cells were cut.
pub fn shorten(cells: [u64; 4], speed: f32) -> Option<([u64; 4], Vec<usize>)> {
    let name = cells.iter().position(|&c| c as u32 == SHOWER && c >> 32 == 0)?;
    let mut out = cells;
    let mut cut = Vec::new();
    for (i, c) in out.iter_mut().enumerate() {
        if i != name && duration(*c) {
            *c = ((*c as f64 * f64::from(speed)) as u64).max(SHORTEST);
            cut.push(i);
        }
    }
    Some((out, cut))
}

/// The cells the task native takes: four numbers, then the ped (two cells).
pub const ARG_CELLS: i32 = 6;

/// Whether a call carries every cell the mod reads and may write (a negative count is the VM asking for the hash).
pub fn enough_cells(arg_cells: i32) -> bool {
    arg_cells >= ARG_CELLS
}
