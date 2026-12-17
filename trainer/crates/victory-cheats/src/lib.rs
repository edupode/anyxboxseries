//! Julia's Trainer Mod Loader, by edupode (https://github.com/edupode/Xbox-game-trainer): the F8 cheats menu as a DLL
//! for any VIctory build.
//!
//! - In an engine with mod API version 2 (Julia's Launcher 0.3.57 and later), from the mods folder beside
//!   victory.exe: the engine calls [`victory_mod_init`] with its table and draws the page in its own box.
//! - In any other build ([`standalone`]): loaded from `%LOCALAPPDATA%ictory\mods` (NV, NV-Next, Foxhound) or
//!   put in the game by the Julia's Trainer Mod Loader launcher; the DLL finds the game itself and draws the page in a
//!   window of its own ([`overlay`]).
//!
//! Either way the trainer hooks the game's own cheat-input handler and calls the game's functions, and the
//! memory search and the cheats table work on the title's memory.
//!
//! Credits are part of the program and shown on every page: keep them, as the license asks
//! (LICENSE, section 7(b)).
//!
//! Credits: game functions from VIper's map (Whiplash, LGPL); script native handlers from rage.tools'
//! table for this build; native names and parameters from ScriptHook VI's NativeDB (CC BY 4.0).

use std::ffi::c_void;
use std::sync::{Mutex, MutexGuard};

pub mod api;
pub mod cheats;
pub mod cheatwatch;
pub mod overlay;
pub mod page;
pub mod standalone;
mod story_npc;
pub mod trainer;
pub mod ui;

/// The page's title: whose trainer this is.
pub const TITLE: &str = "XBOX GAME TRAINER BY EDUPODE";
/// The credits, on the page, in the overlay and in the log. Keep them (LICENSE, section 7(b)).
pub const CREDITS_LINE: &str = " CREDITS: EDUPODE - GITHUB.COM/EDUPODE/XBOX-GAME-TRAINER";

/// The credits, for anyone who asks the DLL (a NUL-terminated string).
#[unsafe(no_mangle)]
pub extern "C" fn xbox_game_trainer_credits() -> *const std::ffi::c_char {
    c"Julia's Trainer Mod Loader (formerly Xbox Game Trainer) by edupode - https://github.com/edupode/Xbox-game-trainer".as_ptr()
}

/// Windows calls this when the DLL is loaded: a build without a mod loader for it gets the standalone start.
#[unsafe(no_mangle)]
pub extern "system" fn DllMain(_module: *mut c_void, reason: u32, _reserved: *mut c_void) -> i32 {
    const DLL_PROCESS_ATTACH: u32 = 1;
    if reason == DLL_PROCESS_ATTACH {
        standalone::attach();
    }
    1
}

fn lock<T>(m: &Mutex<T>) -> MutexGuard<'_, T> {
    m.lock().unwrap_or_else(|e| e.into_inner())
}

static PAGE: Mutex<Option<page::Page>> = Mutex::new(None);

/// Every frame, on the engine's presenting thread (or the standalone start's own): the cheats' own work, then
/// the page's keys and, when anything changed while it is open, its lines to whoever draws them.
pub(crate) extern "C" fn every_frame(_: *mut c_void) {
    cheats::frame();
    let mut page = lock(&PAGE);
    let page = page.get_or_insert_with(page::Page::new);
    if page.frame() && page::Page::open() {
        api::show(&page.rows());
    }
}

/// The log of this DLL goes into the engine's (`tracing` here has a dispatcher of its own).
pub(crate) mod logging {
    use std::io::Write;

    pub struct ToEngine(Vec<u8>);

    impl Write for ToEngine {
        fn write(&mut self, buf: &[u8]) -> std::io::Result<usize> {
            self.0.extend_from_slice(buf);
            Ok(buf.len())
        }
        fn flush(&mut self) -> std::io::Result<()> {
            Ok(())
        }
    }

    impl Drop for ToEngine {
        fn drop(&mut self) {
            let text = String::from_utf8_lossy(&self.0);
            for line in text.lines().filter(|l| !l.trim().is_empty()) {
                crate::api::log(line);
            }
        }
    }

    pub fn install() {
        let filter = tracing_subscriber::EnvFilter::try_from_env("VICTORY_CHEATS_LOG").unwrap_or_else(|_| tracing_subscriber::EnvFilter::new("info"));
        let _ = tracing_subscriber::fmt()
            .with_env_filter(filter)
            .with_ansi(false)
            .without_time()
            .with_writer(|| ToEngine(Vec::new()))
            .try_init();
    }
}

/// The entry the engine calls (mod API version 2 or later).
///
/// # Safety
/// Called once by the engine with a table that lives for the whole run.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn victory_mod_init(table: *const victory_mod_api::ModApi) -> i32 {
    standalone::ENGINE.store(true, std::sync::atomic::Ordering::Relaxed);
    // SAFETY: the engine's table, alive for the whole run.
    let Some(table) = (unsafe { table.as_ref() }) else { return 1 };
    if table.version < 2 {
        // An engine without the F8 page in its mod API: say so in its log and stay out of the way.
        let note = c"Julia's Trainer Mod Loader needs Julia's Launcher 0.3.57 or later (mod API version 2)";
        (table.log)(note.as_ptr());
        return 2;
    }
    if !standalone::claim() {
        let note = c"Julia's Trainer Mod Loader by edupode: already running in this game (a second copy stays out)";
        (table.log)(note.as_ptr());
        return 3;
    }
    api::set(table);
    logging::install();
    cheats::set_image(table.image_base, table.image_size);
    if let Some(dir) = api::mods_dir() {
        cheats::load_table(&dir);
        trainer::install(&dir);
    }
    (table.on_frame)(every_frame, std::ptr::null_mut());
    tracing::warn!("{} {}: F8 opens the cheats", CREDITS_LINE.trim(), env!("CARGO_PKG_VERSION"));
    0
}
