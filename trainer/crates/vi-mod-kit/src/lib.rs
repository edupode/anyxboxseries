//! Julia's Trainer Mod Loader (formerly Xbox Game Trainer), by edupode: https://github.com/edupode/Xbox-game-trainer
//!
//! What every mod of the catalog shares. A mod is a DLL that declares itself with [`declare_mod!`]: it starts the
//! same way on every build (VIctory's mod loader calls `victory_mod_init`; NV, NV-Next, Foxhound and larp load
//! the DLL from a folder; the launcher injects it into the rest), finds the game's image, reads `<id>.ini`
//! beside itself, logs to `%LOCALAPPDATA%\XboxGameTrainer\mods\<id>\logs`, and runs on the game's own thread
//! (the hook the trainer and every mod share, `vi_game::thread`).

mod ini;
pub mod keys;
pub mod natives;
pub mod space;
#[doc(hidden)]
pub mod start;

pub use ini::Ini;
pub use start::{Ctx, claim, mutex_name};
pub use vi_game;
pub use victory_mod_api::ModApi;

/// What a mod is: its catalog id, its version, what it does once the game is found (`start`) and what it does on
/// the game thread every frame (`tick`, with the milliseconds since the mod started). Both run on the game
/// thread; a panic in either turns the mod off (logged), the game goes on.
pub struct ModInfo {
    pub id: &'static str,
    pub version: &'static str,
    pub start: fn(&Ctx),
    pub tick: fn(&Ctx, u64),
}

/// A catalog id: 1 to 40 of `a-z`, `0-9` and `-`.
pub fn valid_id(id: &str) -> bool {
    (1..=40).contains(&id.len()) && id.bytes().all(|b| b.is_ascii_lowercase() || b.is_ascii_digit() || b == b'-')
}

/// Declares the DLL's mod: `vi_mod_kit::declare_mod!(ModInfo { id: "doors", version: "1.0.0", start, tick });`
/// exports `DllMain` (the start on builds that load or inject the DLL) and `victory_mod_init` (VIctory's mod loader).
#[macro_export]
macro_rules! declare_mod {
    ($info:expr) => {
        static __VI_MOD_INFO: $crate::ModInfo = $info;

        #[unsafe(no_mangle)]
        pub extern "system" fn DllMain(_module: *mut ::std::ffi::c_void, reason: u32, _reserved: *mut ::std::ffi::c_void) -> i32 {
            if reason == 1 {
                $crate::start::attach(&__VI_MOD_INFO);
            }
            1
        }

        /// # Safety
        /// Called once by VIctory's mod loader with a table that lives for the whole run.
        #[unsafe(no_mangle)]
        pub unsafe extern "C" fn victory_mod_init(table: *const $crate::ModApi) -> i32 {
            // SAFETY: the engine's table, alive for the whole run (or null).
            unsafe { $crate::start::engine(table) }
        }
    };
}
