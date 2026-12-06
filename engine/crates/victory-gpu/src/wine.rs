//! Running under Wine or Proton (Linux, Steam Deck): the settings that are fastest on Windows are the slowest
//! there, and two of them break. Measured by a Linux tester on an RX 9070 XT (CachyOS, proton-cachyos 11 with
//! vkd3d-proton 3.2, November 2026), on several VIctory builds:
//!
//! - title-memory bookkeeping (mapping views, write-watch, `VirtualQuery`, `VirtualProtect`) is a round trip to
//!   the single-threaded wineserver, and a page fault is a Linux signal then Wine's exception dispatch: the
//!   designs built on cheap faults and many small memory calls cost the most;
//! - `VICTORY_THIN=0 JOIN_PARTS=1 UPLOAD_AHEAD=0 PIPELINE_WAIT_MS=30` took foxhound from 328 ms to 117 ms a frame
//!   (3.1 to 8.6 fps); `THIN` was about 9x slower on avatarmanz's builds too;
//! - `PORT_CONSTANTS=1` drew an all-black window under RADV/vkd3d, `FAULT_UNLOCKED=1` and the fault-redirected
//!   safe copy (`SAFE_COPY`) crashed on faults Wine did not route in time, `CARD_STEPS=2` corrupted faces on
//!   RDNA 3/4;
//! - `SUBMIT_SPLIT` and `PORT_GUARD` (0.3.60) have not been tried under Wine;
//! - six pipelines never finish compiling on RADV, so a long pipeline wait is spent every frame.
//!
//! So under Wine (ntdll exports `wine_get_version`) these are set before anything reads them, whatever the
//! launcher chose; `VICTORY_WINE=0` keeps the launcher's. Windows is never touched.

/// The settings for Wine, and why each.
const UNDER_WINE: [(&str, &str); 11] = [
    ("VICTORY_THIN", "0"),
    ("VICTORY_JOIN_PARTS", "1"),
    ("VICTORY_UPLOAD_AHEAD", "0"),
    ("VICTORY_UNDER_WIDE", "0"),
    ("VICTORY_PIPELINE_WAIT_MS", "30"),
    ("VICTORY_FAULT_UNLOCKED", "0"),
    ("VICTORY_PORT_CONSTANTS", "0"),
    ("VICTORY_SAFE_COPY", "0"),
    ("VICTORY_CARD_STEPS", "1"),
    // Not tried under Wine yet (0.3.60): as before there.
    ("VICTORY_SUBMIT_SPLIT", "0"),
    ("VICTORY_PORT_GUARD", "0"),
];

/// Wine's version when this runs under Wine or Proton.
pub fn version() -> Option<String> {
    use windows_sys::Win32::System::LibraryLoader::{GetModuleHandleA, GetProcAddress};
    // SAFETY: plain lookups in ntdll, always loaded; the export, when there, is `const char* wine_get_version()`.
    unsafe {
        let ntdll = GetModuleHandleA(c"ntdll.dll".as_ptr().cast());
        if ntdll.is_null() {
            return None;
        }
        let f = GetProcAddress(ntdll, c"wine_get_version".as_ptr().cast())?;
        let get: extern "C" fn() -> *const std::ffi::c_char = std::mem::transmute(f);
        let p = get();
        Some(if p.is_null() { "?".to_owned() } else { std::ffi::CStr::from_ptr(p).to_string_lossy().into_owned() })
    }
}

/// Under Wine, puts [`UNDER_WINE`] into the environment and says so. Called at the start of a run, before any
/// setting is read.
pub fn adjust() {
    let Some(v) = version() else { return };
    if std::env::var_os("VICTORY_WINE").is_some_and(|w| w == "0") {
        println!("wine           {v}: VICTORY_WINE=0, the launcher's settings are kept");
        return;
    }
    let mut changed = Vec::new();
    for (k, value) in UNDER_WINE {
        if std::env::var(k).ok().as_deref() != Some(value) {
            // SAFETY: at the start of a run, before the title or the host GPU start their threads or read these.
            unsafe { std::env::set_var(k, value) };
            changed.push(format!("{k}={value}"));
        }
    }
    println!("wine           {v}: the settings that are fast under Wine/Proton ({}; VICTORY_WINE=0 keeps the launcher's)", if changed.is_empty() { "already set".to_owned() } else { changed.join(" ") });
}
