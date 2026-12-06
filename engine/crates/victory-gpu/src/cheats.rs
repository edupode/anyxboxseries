//! The mods' host: what the engine gives the DLLs of the mods folder (`victory_mod_init`,
//! [`victory_mod_api::ModApi`]): the title's image, reading and writing its memory, lines of their own in
//! the F8 menu, a call every frame, and (version 2) the F8 page itself for the mod that draws it.
//!
//! The F8 cheats (the trainer, the memory search, the cheats table) are a mod of their own since 0.3.57
//! (Xbox Game Trainer by edupode, github.com/edupode/Xbox-game-trainer: `victory_cheats.dll` in the mods folder): without it F8 opens nothing.

use std::ffi::{CStr, CString, c_char, c_void};
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::{Mutex, MutexGuard, OnceLock};

use windows_sys::Win32::System::Diagnostics::Debug::{ReadProcessMemory, WriteProcessMemory};
use windows_sys::Win32::System::Threading::GetCurrentProcess;

pub use victory_mod_api::{ModApi, OtherModLine, PageLine, VERSION as MOD_API_VERSION};

/// The F8 page is shown: the title gets no keyboard meanwhile (read by the input module, as for F1).
pub static CHEATS_OPEN: AtomicBool = AtomicBool::new(false);

static IMAGE: Mutex<(usize, usize)> = Mutex::new((0, 0));

fn lock<T>(m: &Mutex<T>) -> MutexGuard<'_, T> {
    m.lock().unwrap_or_else(|e| e.into_inner())
}

/// Where the title's image is mapped (its base and size), for mods.
pub fn set_image(base: usize, size: usize) {
    *lock(&IMAGE) = (base, size);
}

pub fn image() -> (usize, usize) {
    *lock(&IMAGE)
}

/// Reads `out.len()` bytes of our memory at `at`; false when any of them cannot be read.
pub fn read(at: usize, out: &mut [u8]) -> bool {
    let mut n = 0;
    // SAFETY: our own process; the call checks the pages and fails instead of faulting.
    unsafe { ReadProcessMemory(GetCurrentProcess(), at as *const c_void, out.as_mut_ptr().cast(), out.len(), &mut n) != 0 && n == out.len() }
}

/// Writes `data` into our memory at `at`; false when it could not.
pub fn write(at: usize, data: &[u8]) -> bool {
    let mut n = 0;
    // SAFETY: as in `read`.
    unsafe { WriteProcessMemory(GetCurrentProcess(), at as *const c_void, data.as_ptr().cast(), data.len(), &mut n) != 0 && n == data.len() }
}

/// A line a mod added to the menu: a switch (on or off) or an action.
pub struct ModLine {
    pub name: String,
    pub on: Option<bool>,
    switch: Option<extern "C" fn(bool, *mut c_void)>,
    action: Option<extern "C" fn(*mut c_void)>,
    user: usize,
}

impl ModLine {
    /// Runs the line: flips a switch, or does the action.
    pub fn run(&mut self) {
        if let (Some(f), Some(on)) = (self.switch, self.on) {
            self.on = Some(!on);
            f(!on, self.user as *mut c_void);
        } else if let Some(f) = self.action {
            f(self.user as *mut c_void);
        }
    }
}

pub fn mod_lines() -> MutexGuard<'static, Vec<ModLine>> {
    static L: Mutex<Vec<ModLine>> = Mutex::new(Vec::new());
    lock(&L)
}

type FrameCall = (extern "C" fn(*mut c_void), usize);

fn frame_calls() -> MutexGuard<'static, Vec<FrameCall>> {
    static F: Mutex<Vec<FrameCall>> = Mutex::new(Vec::new());
    lock(&F)
}

/// Every frame, on the presenting thread: the mods' calls.
pub fn frame() {
    let calls: Vec<FrameCall> = frame_calls().clone();
    for (f, user) in calls {
        f(user as *mut c_void);
    }
}

// --- The F8 page a mod draws (version 2) ---------------------------------------------------------------

/// A line of the page: its bytes, the tone of each, the tone behind them.
#[derive(Clone)]
pub struct PageText {
    pub text: String,
    pub tones: Vec<u8>,
    pub bg: u8,
}

static PAGE: Mutex<Vec<PageText>> = Mutex::new(Vec::new());
static PAGE_NEW: AtomicBool = AtomicBool::new(false);

/// The page's lines, when they changed since the last call.
pub fn take_page() -> Option<Vec<PageText>> {
    PAGE_NEW.swap(false, Ordering::AcqRel).then(|| lock(&PAGE).clone())
}

/// The page's lines as they stand.
pub fn page() -> Vec<PageText> {
    lock(&PAGE).clone()
}

fn text(p: *const c_char) -> String {
    if p.is_null() {
        return String::new();
    }
    // SAFETY: the mod passes a NUL-terminated string.
    unsafe { CStr::from_ptr(p) }.to_string_lossy().into_owned()
}

extern "C" fn api_read(at: usize, out: *mut u8, len: usize) -> bool {
    if out.is_null() {
        return false;
    }
    // SAFETY: the mod gives room for `len` bytes.
    read(at, unsafe { std::slice::from_raw_parts_mut(out, len) })
}

extern "C" fn api_write(at: usize, data: *const u8, len: usize) -> bool {
    if data.is_null() {
        return false;
    }
    // SAFETY: the mod gives `len` bytes.
    write(at, unsafe { std::slice::from_raw_parts(data, len) })
}

extern "C" fn api_log(line: *const c_char) {
    tracing::warn!("mod: {}", text(line));
}

extern "C" fn api_add_switch(name: *const c_char, f: extern "C" fn(bool, *mut c_void), user: *mut c_void) {
    mod_lines().push(ModLine { name: text(name).to_ascii_uppercase(), on: Some(false), switch: Some(f), action: None, user: user as usize });
}

extern "C" fn api_add_action(name: *const c_char, f: extern "C" fn(*mut c_void), user: *mut c_void) {
    mod_lines().push(ModLine { name: text(name).to_ascii_uppercase(), on: None, switch: None, action: Some(f), user: user as usize });
}

extern "C" fn api_on_frame(f: extern "C" fn(*mut c_void), user: *mut c_void) {
    frame_calls().push((f, user as usize));
}

extern "C" fn api_show_page(lines: *const PageLine, n: usize) {
    if lines.is_null() {
        return;
    }
    // SAFETY: the mod passes `n` lines, each with `len` bytes of text and of tones.
    let lines = unsafe { std::slice::from_raw_parts(lines, n) };
    let page: Vec<PageText> = lines
        .iter()
        .map(|l| {
            if l.text.is_null() || l.tones.is_null() {
                return PageText { text: String::new(), tones: Vec::new(), bg: l.bg };
            }
            let len = l.len.min(victory_mod_api::COLUMNS);
            // SAFETY: as above.
            let (bytes, tones) = unsafe { (std::slice::from_raw_parts(l.text, len), std::slice::from_raw_parts(l.tones, len)) };
            PageText { text: bytes.iter().map(|&b| if b.is_ascii() && !b.is_ascii_control() { b as char } else { '?' }).collect(), tones: tones.to_vec(), bg: l.bg }
        })
        .collect();
    *lock(&PAGE) = page;
    PAGE_NEW.store(true, Ordering::Release);
}

extern "C" fn api_page_open(open: bool) {
    CHEATS_OPEN.store(open, Ordering::Relaxed);
    PAGE_NEW.store(true, Ordering::Release);
}

extern "C" fn api_settings_open() -> bool {
    crate::SETTINGS_MENU_OPEN.load(Ordering::Relaxed)
}

extern "C" fn api_close_settings() {
    crate::SETTINGS_MENU_OPEN.store(false, Ordering::Relaxed);
}

extern "C" fn api_other_mod_line(i: usize, out: *mut OtherModLine) -> bool {
    let lines = mod_lines();
    let (Some(line), Some(out)) = (lines.get(i), (!out.is_null()).then_some(out)) else { return false };
    let mut o = OtherModLine::default();
    let bytes = line.name.as_bytes();
    let n = bytes.len().min(o.label.len() - 1);
    o.label[..n].copy_from_slice(&bytes[..n]);
    o.switch = line.on.is_some();
    o.on = line.on.unwrap_or(false);
    // SAFETY: the mod gives room for one line.
    unsafe { out.write(o) };
    true
}

extern "C" fn api_other_mod_run(i: usize) {
    if let Some(line) = mod_lines().get_mut(i) {
        line.run();
    }
}

/// What the Xbox Game Trainer launcher looks for in victory.exe to know it can load the trainer.
#[used]
static API_MARKER: [u8; 18] = *b"VICTORY_MOD_API=2\0";

/// The table handed to every mod; `dir` is the mods folder.
pub fn mod_api(dir: &std::path::Path) -> ModApi {
    std::hint::black_box(&API_MARKER);
    static DIR: OnceLock<CString> = OnceLock::new();
    let dir = DIR.get_or_init(|| CString::new(dir.to_string_lossy().into_owned()).unwrap_or_default());
    let (image_base, image_size) = image();
    ModApi {
        version: MOD_API_VERSION,
        image_base,
        image_size,
        read: api_read,
        write: api_write,
        log: api_log,
        add_switch: api_add_switch,
        add_action: api_add_action,
        on_frame: api_on_frame,
        mods_dir: dir.as_ptr(),
        show_page: api_show_page,
        page_open: api_page_open,
        settings_open: api_settings_open,
        close_settings: api_close_settings,
        other_mod_line: api_other_mod_line,
        other_mod_run: api_other_mod_run,
    }
}
