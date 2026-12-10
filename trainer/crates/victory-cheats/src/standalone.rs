//! The cheats in a VIctory build without mod API version 2: NV, NV-Next and Foxhound load every DLL of
//! `%LOCALAPPDATA%\victory\mods`; other builds get the DLL from the Julia's Trainer Mod Loader launcher, which puts it
//! in the game when it starts. Nobody hands over the title's image, a frame call or a box to draw in, so the DLL
//! finds the image itself, runs the page on a thread of its own and draws it in its own window.
//!
//! Julia's Trainer Mod Loader by edupode: https://github.com/edupode/Xbox-game-trainer

use std::path::PathBuf;
use std::sync::atomic::{AtomicBool, Ordering};
use std::time::{Duration, Instant};


/// An engine called `victory_mod_init` (whatever its version): it hosts the DLL, or said no; either way the
/// standalone start stays out.
pub static ENGINE: AtomicBool = AtomicBool::new(false);

/// How long the image is looked for before the DLL gives up (a process that is not the game: a launcher).
const LOOK_FOR: Duration = Duration::from_secs(20 * 60);

/// Takes this process for this copy of the DLL: false when another copy (loaded from another folder, or by
/// the engine and again by the launcher) already runs the cheats here.
pub fn claim() -> bool {
    use windows_sys::Win32::Foundation::{ERROR_ALREADY_EXISTS, GetLastError};
    use windows_sys::Win32::System::Threading::CreateMutexW;
    let name: Vec<u16> = format!(r"Local\XboxGameTrainer-{}", std::process::id()).encode_utf16().chain(Some(0)).collect();
    // SAFETY: a named mutex of our own, kept for the whole run (never closed).
    let h = unsafe { CreateMutexW(std::ptr::null(), 0, name.as_ptr()) };
    // SAFETY: a plain query, right after the call.
    !h.is_null() && unsafe { GetLastError() } != ERROR_ALREADY_EXISTS
}

/// Called when the DLL is loaded (DllMain): the rest happens on a thread of its own, once the loader let go.
pub fn attach() {
    let _ = std::thread::Builder::new().name("xbox game trainer".into()).spawn(run);
}

/// `%LOCALAPPDATA%\XboxGameTrainer`: the trainer's files and its logs.
fn home() -> Option<PathBuf> {
    Some(PathBuf::from(std::env::var_os("LOCALAPPDATA")?).join("XboxGameTrainer"))
}

fn run() {
    // An engine with a mod loader calls victory_mod_init right after loading the DLL.
    std::thread::sleep(Duration::from_millis(1500));
    if ENGINE.load(Ordering::Relaxed) || std::env::var_os("XBOX_GAME_TRAINER").is_some_and(|v| v == "0") || !claim() {
        return;
    }
    let Some(home) = home() else { return };
    let logs = home.join("logs");
    let _ = std::fs::create_dir_all(&logs);
    let secs = std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map_or(0, |d| d.as_secs());
    let log_path = logs.join(format!("trainer-{secs}-{}.log", std::process::id()));
    let Ok(log) = std::fs::File::create(&log_path) else { return };
    crate::api::set_alone(home.clone(), log);
    crate::logging::install();
    let exe = std::env::current_exe().map(|p| p.display().to_string()).unwrap_or_default();
    tracing::warn!("{} {} - loaded without an engine table, in {exe}", crate::CREDITS_LINE.trim(), env!("CARGO_PKG_VERSION"));
    let started = Instant::now();
    let (base, size) = loop {
        if let Some(found) = find_title() {
            break found;
        }
        if started.elapsed() > LOOK_FOR {
            tracing::warn!("no game image in this process after 20 minutes: the cheats stay off here");
            return;
        }
        std::thread::sleep(Duration::from_millis(500));
    };
    // The engine maps and patches the image before the title runs: a moment for it to finish.
    std::thread::sleep(Duration::from_secs(3));
    if !crate::trainer::title_at(base) {
        tracing::warn!(base = format_args!("{base:#x}"), "the game image changed after it was found: the cheats stay off");
        return;
    }
    tracing::warn!(base = format_args!("{base:#x}"), size, waited_ms = started.elapsed().as_millis() as u64, "found the game's image");
    crate::cheats::set_image(base, size);
    crate::cheats::load_table(&home);
    crate::trainer::install(&home);
    crate::overlay::start();
    // The frame call an engine would make, about 60 times a second.
    loop {
        crate::every_frame(std::ptr::null_mut());
        std::thread::sleep(Duration::from_millis(16));
    }
}

/// The title's image: the allocation whose bytes at the game's cheat-input handler are the game's (hooked or not).
fn find_title() -> Option<(usize, usize)> {
    vi_game::image::find_title(crate::trainer::title_at)
}
