//! An example VIctory mod. The engine loads every DLL in the `mods` folder beside victory.exe and calls
//! `victory_mod_init` with this table (`crates/victory-gpu/src/cheats.rs`, `ModApi`, version 1).
use std::ffi::{c_char, c_void};
use std::sync::atomic::{AtomicBool, AtomicU64, Ordering};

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
}

static API: std::sync::OnceLock<&'static ModApi> = std::sync::OnceLock::new();
static COUNTING: AtomicBool = AtomicBool::new(false);
static FRAMES: AtomicU64 = AtomicU64::new(0);

fn log(text: &str) {
    if let Some(api) = API.get() {
        let line = std::ffi::CString::new(text).unwrap_or_default();
        (api.log)(line.as_ptr());
    }
}

extern "C" fn counting(on: bool, _: *mut c_void) {
    COUNTING.store(on, Ordering::Relaxed);
    log(if on { "hello-mod: counting frames" } else { "hello-mod: stopped counting" });
}

extern "C" fn say_image(_: *mut c_void) {
    if let Some(api) = API.get() {
        let mut first = [0u8; 2];
        let read = (api.read)(api.image_base, first.as_mut_ptr(), 2);
        log(&format!("hello-mod: the title's image at {:#x}, {} bytes, starts with {:?} (read {read})", api.image_base, api.image_size, std::str::from_utf8(&first).unwrap_or("?")));
    }
}

extern "C" fn every_frame(_: *mut c_void) {
    if COUNTING.load(Ordering::Relaxed) {
        let n = FRAMES.fetch_add(1, Ordering::Relaxed) + 1;
        if n % 300 == 0 {
            log(&format!("hello-mod: {n} frames"));
        }
    }
}

/// # Safety
/// Called once by the engine with a table that lives for the whole run.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn victory_mod_init(api: *const ModApi) -> i32 {
    // SAFETY: the engine's table, alive for the whole run.
    let Some(api) = (unsafe { api.as_ref() }) else { return 1 };
    if api.version < 1 {
        return 2;
    }
    let _ = API.set(api);
    (api.add_switch)(c"Hello mod: count frames".as_ptr(), counting, std::ptr::null_mut());
    (api.add_action)(c"Hello mod: say the image".as_ptr(), say_image, std::ptr::null_mut());
    (api.on_frame)(every_frame, std::ptr::null_mut());
    log("hello-mod: ready");
    0
}
