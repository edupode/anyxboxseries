//! The mod loader: every DLL in the mods folder (`VICTORY_MODS_DIR`, else `mods` beside victory.exe) is
//! loaded before the title starts, and its `victory_mod_init` is called with the table of
//! [`victory_gpu::cheats::ModApi`]: the title's image, reading and writing its memory, lines of its own in
//! the F8 menu and a call every frame. `VICTORY_MODS=0` loads none. A mod is someone's code run inside
//! the game: only DLLs the player put there are loaded, and each is named in the log.

use std::os::windows::ffi::OsStrExt;
use std::path::PathBuf;

use windows_sys::Win32::System::LibraryLoader::{GetProcAddress, LoadLibraryW};

type Init = unsafe extern "C" fn(*const victory_gpu::cheats::ModApi) -> i32;

/// The folder mods are loaded from.
pub fn folder() -> Option<PathBuf> {
    if let Some(dir) = std::env::var_os("VICTORY_MODS_DIR") {
        return Some(PathBuf::from(dir));
    }
    Some(std::env::current_exe().ok()?.parent()?.join("mods"))
}

/// Loads the mods for the title mapped at `base` with `size` bytes; how many started.
pub fn load(base: usize, size: usize) -> usize {
    victory_gpu::cheats::set_image(base, size);
    let Some(dir) = folder() else { return 0 };
    // The F8 cheats (trainer, memory search, cheats table) are a mod of their own: victory_cheats.dll.
    if std::env::var_os("VICTORY_MODS").is_some_and(|v| v == "0") {
        return 0;
    }
    let Ok(entries) = std::fs::read_dir(&dir) else { return 0 };
    let mut dlls: Vec<PathBuf> = entries
        .filter_map(|e| e.ok().map(|e| e.path()))
        .filter(|p| p.extension().is_some_and(|x| x.eq_ignore_ascii_case("dll")))
        .collect();
    dlls.sort();
    // The table outlives every mod: they may keep its pointer.
    let api: &'static victory_gpu::cheats::ModApi = Box::leak(Box::new(victory_gpu::cheats::mod_api(&dir)));
    let mut started = 0;
    for path in dlls {
        let wide: Vec<u16> = path.as_os_str().encode_wide().chain(Some(0)).collect();
        // SAFETY: a NUL-terminated path; loading a DLL the player put in the mods folder.
        let module = unsafe { LoadLibraryW(wide.as_ptr()) };
        if module.is_null() {
            tracing::warn!(path = %path.display(), error = %std::io::Error::last_os_error(), "mod: could not be loaded");
            continue;
        }
        // SAFETY: a loaded module and a NUL-terminated name.
        let Some(init) = (unsafe { GetProcAddress(module, c"victory_mod_init".as_ptr().cast()) }) else {
            tracing::warn!(path = %path.display(), "mod: no victory_mod_init, left loaded and unused");
            continue;
        };
        // SAFETY: the mod's entry has the signature the API documents.
        let init: Init = unsafe { std::mem::transmute::<unsafe extern "system" fn() -> isize, Init>(init) };
        // SAFETY: as above; the table lives for the whole run.
        let code = unsafe { init(std::ptr::from_ref(api)) };
        if code == 0 {
            started += 1;
            tracing::warn!(path = %path.display(), "mod: loaded");
        } else {
            tracing::warn!(path = %path.display(), code, "mod: its init failed");
        }
    }
    started
}
