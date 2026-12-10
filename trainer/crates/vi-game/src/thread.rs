//! One hook on the game's own thread for the trainer and every mod.
//!
//! The game's cheat-input job runs on its worker threads every frame; code that calls natives must run there.
//! The first module (the trainer or a mod) that finds the job's first bytes as the game has them puts a jump there
//! (`hook::detour`) and publishes, in a named file mapping, the address of its `register`. Every later module finds
//! the mapping and registers its callback there instead of patching the same bytes a second time.
//! Callbacks run one frame at a time, one worker at a time, in the order they registered. A callback must not
//! panic out of itself (an `extern "C"` function that panics ends the game): the mod kit wraps a mod's code.

use std::ffi::c_void;
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::{Mutex, MutexGuard};

use crate::site::{self, Site};

/// The game's cheat-input handler (1.0.2.1, from VIper's map): `push rsi; push rdi; push rbx; sub rsp, 0x30` is
/// replaced by the jump (7 bytes, position independent).
pub const GAME_THREAD_SITE: Site = Site {
    name: "CHEAT_PROCESS_PAD_INPUT",
    rva: 0x01BA_E8B0,
    bytes: &[0x56, 0x57, 0x53, 0x48, 0x83, 0xec, 0x30, 0x8b, 0x35, 0x93, 0x56, 0xe0, 0x08, 0xb1, 0x01, 0x83, 0xce, 0x08, 0xe8, 0x49, 0xea, 0x40, 0x03],
};
const HOOK_LEN: usize = 7;
const MAGIC: u32 = 0x4A54_4D4C; // "JTML"
const VERSION: u32 = 1;

pub type Callback = extern "C" fn(*mut c_void);

/// How a module got onto the game thread.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Attach {
    /// It put the jump in and holds the registry.
    Installed,
    /// Another module had: it registered there.
    Joined,
}

/// The callbacks, in the order they came.
#[derive(Default)]
pub struct Registry {
    items: Vec<(Callback, usize)>,
}

impl Registry {
    pub const fn new() -> Self {
        Registry { items: Vec::new() }
    }
    pub fn add(&mut self, cb: Callback, ctx: *mut c_void) {
        self.items.push((cb, ctx as usize));
    }
    pub fn len(&self) -> usize {
        self.items.len()
    }
    pub fn is_empty(&self) -> bool {
        self.items.is_empty()
    }
    /// Runs every callback once, in order.
    pub fn run_all(&self) {
        for &(cb, ctx) in &self.items {
            cb(ctx as *mut c_void);
        }
    }
}

/// What the mapping holds.
#[repr(C)]
struct Shared {
    magic: u32,
    version: u32,
    register: extern "C" fn(Callback, *mut c_void) -> bool,
}

static REGISTRY: Mutex<Registry> = Mutex::new(Registry::new());
static RUNNING: AtomicBool = AtomicBool::new(false);

fn lock<T>(m: &Mutex<T>) -> MutexGuard<'_, T> {
    m.lock().unwrap_or_else(|e| e.into_inner())
}

/// The mapping's name in the process `pid`.
pub fn mapping_name(pid: u32) -> String {
    format!(r"Local\JuliasTrainerModLoader-GameThread-{pid}")
}

fn wide(s: &str) -> Vec<u16> {
    s.encode_utf16().chain(Some(0)).collect()
}

/// Whether `bytes` (the site's length) are the game's, or the game's with a hook's jump over the first 7.
pub fn head_ok(bytes: &[u8]) -> bool {
    let s = &GAME_THREAD_SITE;
    if bytes.len() < s.bytes.len() || bytes[HOOK_LEN..s.bytes.len()] != s.bytes[HOOK_LEN..] {
        return false;
    }
    bytes[..HOOK_LEN] == s.bytes[..HOOK_LEN] || (bytes[0] == 0xE9 && bytes[5..HOOK_LEN] == [0x90, 0x90])
}

/// Whether the image at `base` is the game's, hooked by someone or not.
pub fn site_ok(base: usize) -> bool {
    crate::mem::rd_bytes(base + GAME_THREAD_SITE.rva as usize, GAME_THREAD_SITE.bytes.len()).is_some_and(|b| head_ok(&b))
}

/// How many callbacks this module's registry holds (the installer's: the trainer's or a mod's).
pub fn registered() -> usize {
    lock(&REGISTRY).len()
}

extern "C" fn register_here(cb: Callback, ctx: *mut c_void) -> bool {
    lock(&REGISTRY).add(cb, ctx);
    true
}

/// Called by the stub on a game worker: one worker at a time, the rest pass.
extern "C" fn dispatch() {
    if RUNNING.swap(true, Ordering::Acquire) {
        return;
    }
    // A copy: a callback may register another one without waiting on itself.
    let items = lock(&REGISTRY).items.clone();
    Registry { items }.run_all();
    RUNNING.store(false, Ordering::Release);
}

/// Puts `cb` on the game thread of the image at `base` (see the module's text).
pub fn attach(base: usize, cb: Callback, ctx: *mut c_void) -> Result<Attach, &'static str> {
    attach_at(base, &GAME_THREAD_SITE, cb, ctx)
}

/// As [`attach`], with the site given (the checks use a copy of the bytes at another place).
pub fn attach_at(base: usize, s: &Site, cb: Callback, ctx: *mut c_void) -> Result<Attach, &'static str> {
    use windows_sys::Win32::Foundation::CloseHandle;
    use windows_sys::Win32::System::Threading::{CreateMutexW, ReleaseMutex, WaitForSingleObject};
    let pid = std::process::id();
    let lock_name = wide(&format!("{}-lock", mapping_name(pid)));
    // SAFETY: a named mutex of our own, waited on and let go below.
    let m = unsafe { CreateMutexW(std::ptr::null(), 0, lock_name.as_ptr()) };
    if m.is_null() {
        return Err("the game-thread lock could not be made");
    }
    // SAFETY: the handle just made.
    unsafe { WaitForSingleObject(m, 10_000) };
    let r = attach_locked(base, s, cb, ctx, pid);
    // SAFETY: as above.
    unsafe {
        ReleaseMutex(m);
        CloseHandle(m);
    }
    r
}

fn attach_locked(base: usize, s: &Site, cb: Callback, ctx: *mut c_void, pid: u32) -> Result<Attach, &'static str> {
    if let Some(register) = open_shared(pid) {
        return if register(cb, ctx) { Ok(Attach::Joined) } else { Err("the module on the game thread refused") };
    }
    if !site::matches(base, s) {
        let held = crate::mem::rd_bytes(base + s.rva as usize, s.bytes.len()).unwrap_or_default();
        return Err(if held.first() == Some(&0xE9) {
            "the game-thread function is hooked by something that does not share it (an older trainer?)"
        } else {
            "the game-thread function is not the game's"
        });
    }
    lock(&REGISTRY).add(cb, ctx);
    // SAFETY: the site's 7 bytes were just compared (whole, position-independent instructions).
    unsafe { crate::hook::detour(base + s.rva as usize, HOOK_LEN, dispatch) }?;
    publish(pid)?;
    Ok(Attach::Installed)
}

fn publish(pid: u32) -> Result<(), &'static str> {
    use windows_sys::Win32::Foundation::INVALID_HANDLE_VALUE;
    use windows_sys::Win32::System::Memory::{CreateFileMappingW, FILE_MAP_ALL_ACCESS, MapViewOfFile, PAGE_READWRITE};
    let name = wide(&mapping_name(pid));
    // SAFETY: a page-file mapping of our own, kept open for the whole run (never closed).
    let h = unsafe { CreateFileMappingW(INVALID_HANDLE_VALUE, std::ptr::null(), PAGE_READWRITE, 0, 64, name.as_ptr()) };
    if h.is_null() {
        return Err("the game-thread mapping could not be made");
    }
    // SAFETY: the mapping just made, 64 bytes.
    let view = unsafe { MapViewOfFile(h, FILE_MAP_ALL_ACCESS, 0, 0, 64) };
    if view.Value.is_null() {
        return Err("the game-thread mapping could not be opened");
    }
    let shared = Shared { magic: MAGIC, version: VERSION, register: register_here };
    // SAFETY: 64 writable bytes, more than `Shared`.
    unsafe { std::ptr::write(view.Value.cast::<Shared>(), shared) };
    Ok(())
}

fn open_shared(pid: u32) -> Option<extern "C" fn(Callback, *mut c_void) -> bool> {
    use windows_sys::Win32::System::Memory::{FILE_MAP_READ, MapViewOfFile, OpenFileMappingW};
    let name = wide(&mapping_name(pid));
    // SAFETY: opens a named mapping if there is one; kept open (the view stays readable).
    let h = unsafe { OpenFileMappingW(FILE_MAP_READ, 0, name.as_ptr()) };
    if h.is_null() {
        return None;
    }
    // SAFETY: the mapping just opened, 64 bytes.
    let view = unsafe { MapViewOfFile(h, FILE_MAP_READ, 0, 0, 64) };
    if view.Value.is_null() {
        return None;
    }
    // SAFETY: the publisher wrote a `Shared` there before making it known; read as a copy.
    let shared = unsafe { std::ptr::read(view.Value.cast::<Shared>()) };
    (shared.magic == MAGIC && shared.version >= 1).then_some(shared.register)
}
