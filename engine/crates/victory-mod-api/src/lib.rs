//! The mod API: the table the engine hands each DLL of the mods folder (`victory_mod_init(api) -> i32`,
//! 0: loaded). Shared by the engine (`victory-gpu`, which fills it) and the mods (Xbox Game Trainer's `victory-cheats`, github.com/edupode/Xbox-game-trainer, the F8
//! trainer; `mods/hello-mod`). C layout: a mod built with an older version of this table reads the fields
//! it knows, as `version` only grows and fields are only added at the end.
//!
//! - Version 1: the title's image, reading and writing its memory, a log line, lines of a mod's own in the
//!   F8 menu (a switch, an action) and a call every frame.
//! - Version 2: the F8 page itself, for the mod that draws it (the cheats mod): the mods folder, the page's
//!   lines (shown while it is open), opening and closing it (the game's own input is held while it is
//!   open), whether the F1 settings box is open, and the other mods' lines so the page can list them.

use std::ffi::{c_char, c_void};

pub const VERSION: u32 = 2;

/// Columns of a page line (the F1/F8 box's width).
pub const COLUMNS: usize = 64;
/// Lines of a page's middle (between its title and its foot), as the box shows them.
pub const ROWS: usize = 22;

#[repr(C)]
pub struct ModApi {
    pub version: u32,
    pub image_base: usize,
    pub image_size: usize,
    pub read: extern "C" fn(usize, *mut u8, usize) -> bool,
    pub write: extern "C" fn(usize, *const u8, usize) -> bool,
    pub log: extern "C" fn(*const c_char),
    pub add_switch: extern "C" fn(*const c_char, extern "C" fn(bool, *mut c_void), *mut c_void),
    pub add_action: extern "C" fn(*const c_char, extern "C" fn(*mut c_void), *mut c_void),
    pub on_frame: extern "C" fn(extern "C" fn(*mut c_void), *mut c_void),
    // --- version 2 ---
    /// The mods folder (NUL-terminated UTF-8): where `cheats.txt`, `trainer.txt` and `teleports.txt` live.
    pub mods_dir: *const c_char,
    /// The page's lines, copied: shown in the box while the page is open.
    pub show_page: extern "C" fn(*const PageLine, usize),
    /// The page open (true) or closed: while open the game's own keys and pad are held.
    pub page_open: extern "C" fn(bool),
    /// Whether the F1 settings box is open (the page closes for it).
    pub settings_open: extern "C" fn() -> bool,
    /// Closes the F1 settings box (the page takes the box).
    pub close_settings: extern "C" fn(),
    /// The `i`-th line another mod added (a switch or an action); false past the last.
    pub other_mod_line: extern "C" fn(usize, *mut OtherModLine) -> bool,
    /// Runs the `i`-th line another mod added (turns a switch, runs an action).
    pub other_mod_run: extern "C" fn(usize),
}

// SAFETY: the table is filled once by the engine and only read after; its pointers are to static data and
// to `extern "C"` functions.
unsafe impl Sync for ModApi {}
unsafe impl Send for ModApi {}

/// One line of the page: `len` bytes of ASCII text at `text`, `tones` the colour of each byte (`len` of
/// them, [`Tone`] numbers), `bg` the colour behind them.
#[repr(C)]
pub struct PageLine {
    pub text: *const u8,
    pub len: usize,
    pub tones: *const u8,
    pub bg: u8,
}

/// Another mod's line for the page: its label (NUL-terminated, cut at 95 bytes), whether it is a switch,
/// and whether that switch is on.
#[repr(C)]
pub struct OtherModLine {
    pub label: [u8; 96],
    pub switch: bool,
    pub on: bool,
}

impl Default for OtherModLine {
    fn default() -> Self {
        OtherModLine { label: [0; 96], switch: false, on: false }
    }
}

/// The box's colours, by number (the engine's own `Tone`).
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
#[repr(u8)]
pub enum Tone {
    Back = 0,
    Black,
    White,
    Border,
    TitleBar,
    Title,
    Muted,
    Section,
    Rule,
    Label,
    Value,
    Bar,
    Picked,
    Cursor,
    Live,
    Changed,
    Locked,
    Note,
    Link,
}
