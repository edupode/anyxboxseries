//! How a mod starts, on any build.

use std::ffi::c_void;
use std::io::Write;
use std::path::{Path, PathBuf};
use std::sync::atomic::{AtomicBool, AtomicPtr, Ordering};
use std::sync::{Mutex, OnceLock};
use std::time::{Duration, Instant};

use victory_mod_api::ModApi;

use crate::{Ini, ModInfo};

/// What a mod's code gets: the game's image, its ini, and VIctory's table when that engine loaded it.
pub struct Ctx {
    pub base: usize,
    pub size: usize,
    pub ini: Ini,
    pub api: Option<&'static ModApi>,
    id: &'static str,
    log: Mutex<Option<std::fs::File>>,
    started: Instant,
}

impl Ctx {
    /// A line in the mod's log (and VIctory's log when that engine loaded it).
    pub fn log(&self, line: &str) {
        let line = format!("[{}] {line}", self.id);
        if let Some(f) = self.log.lock().unwrap_or_else(|e| e.into_inner()).as_mut() {
            let _ = writeln!(f, "{:>8.1}s {line}", self.started.elapsed().as_secs_f32());
        }
        if let Some(api) = self.api
            && let Ok(c) = std::ffi::CString::new(line)
        {
            (api.log)(c.as_ptr());
        }
    }
}

/// How long the image is looked for before the mod gives up (a process that is not the game: a launcher).
const LOOK_FOR: Duration = Duration::from_secs(20 * 60);

static ENGINE_TABLE: AtomicPtr<ModApi> = AtomicPtr::new(std::ptr::null_mut());
static ENGINE_CALLED: AtomicBool = AtomicBool::new(false);
static CTX: OnceLock<Ctx> = OnceLock::new();
static OFF: AtomicBool = AtomicBool::new(false);
static STARTED: AtomicBool = AtomicBool::new(false);

/// The mutex that keeps a mod to one copy per process.
pub fn mutex_name(id: &str, pid: u32) -> String {
    format!(r"Local\XboxGameTrainerMod-{id}-{pid}")
}

/// Takes the process `pid` for this mod: false when a copy of it already runs there.
pub fn claim(id: &str, pid: u32) -> bool {
    use windows_sys::Win32::Foundation::{ERROR_ALREADY_EXISTS, GetLastError};
    use windows_sys::Win32::System::Threading::CreateMutexW;
    let name: Vec<u16> = mutex_name(id, pid).encode_utf16().chain(Some(0)).collect();
    // SAFETY: a named mutex of our own, kept for the whole run (never closed).
    let h = unsafe { CreateMutexW(std::ptr::null(), 0, name.as_ptr()) };
    // SAFETY: a plain query, right after the call.
    !h.is_null() && unsafe { GetLastError() } != ERROR_ALREADY_EXISTS
}

/// VIctory's mod loader called `victory_mod_init`.
///
/// # Safety
/// `table` is null or the engine's table, alive for the whole run.
pub unsafe fn engine(table: *const ModApi) -> i32 {
    ENGINE_CALLED.store(true, Ordering::Release);
    if table.is_null() {
        return 1;
    }
    ENGINE_TABLE.store(table.cast_mut(), Ordering::Release);
    0
}

/// DllMain: the rest happens on a thread of its own, once the loader let go.
pub fn attach(info: &'static ModInfo) {
    let _ = std::thread::Builder::new().name(format!("mod {}", info.id)).spawn(move || run(info));
}

/// `%LOCALAPPDATA%\XboxGameTrainer\mods\<id>`.
fn home(id: &str) -> Option<PathBuf> {
    Some(PathBuf::from(std::env::var_os("LOCALAPPDATA")?).join("XboxGameTrainer").join("mods").join(id))
}

/// The folder of this DLL (where its ini is).
fn own_dir() -> Option<PathBuf> {
    use windows_sys::Win32::System::LibraryLoader::{
        GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS, GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT, GetModuleFileNameW, GetModuleHandleExW,
    };
    let mut module = std::ptr::null_mut();
    let here = own_dir as *const u16;
    // SAFETY: asks which module holds this function; no reference is taken.
    if unsafe { GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT, here, &mut module) } == 0 {
        return None;
    }
    let mut buf = vec![0u16; 1024];
    // SAFETY: room for 1024 characters.
    let n = unsafe { GetModuleFileNameW(module, buf.as_mut_ptr(), buf.len() as u32) } as usize;
    if n == 0 || n >= buf.len() {
        return None;
    }
    Some(PathBuf::from(String::from_utf16_lossy(&buf[..n])).parent()?.to_path_buf())
}

fn open_log(id: &str) -> Option<std::fs::File> {
    let logs = home(id)?.join("logs");
    std::fs::create_dir_all(&logs).ok()?;
    let secs = std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map_or(0, |d| d.as_secs());
    std::fs::File::create(logs.join(format!("{id}-{secs}-{}.log", std::process::id()))).ok()
}

fn read_ini(dir: Option<&Path>, id: &str) -> Ini {
    dir.and_then(|d| std::fs::read_to_string(d.join(format!("{id}.ini"))).ok()).map(|t| Ini::parse(&t)).unwrap_or_default()
}

fn run(info: &'static ModInfo) {
    // An engine with a mod loader calls victory_mod_init right after loading the DLL.
    std::thread::sleep(Duration::from_millis(1500));
    if !crate::valid_id(info.id) || !claim(info.id, std::process::id()) {
        return;
    }
    // SAFETY: the engine's table lives for the whole run.
    let api: Option<&'static ModApi> = unsafe { ENGINE_TABLE.load(Ordering::Acquire).as_ref() };
    let log = open_log(info.id);
    let started = Instant::now();
    let found = match api {
        Some(t) if t.image_base != 0 => Some((t.image_base, t.image_size)),
        _ => loop {
            if let Some(f) = vi_game::image::find_title(vi_game::thread::site_ok) {
                break Some(f);
            }
            if started.elapsed() > LOOK_FOR {
                break None;
            }
            std::thread::sleep(Duration::from_millis(500));
        },
    };
    let dir = own_dir();
    let ctx = Ctx { base: 0, size: 0, ini: read_ini(dir.as_deref(), info.id), api, id: info.id, log: Mutex::new(log), started };
    let exe = std::env::current_exe().map(|p| p.display().to_string()).unwrap_or_default();
    ctx.log(&format!("{} {} (Julia's Trainer Mod Loader by edupode) in {exe}, engine table: {}", info.id, info.version, api.is_some()));
    let Some((base, size)) = found else {
        ctx.log("no game image in this process after 20 minutes: the mod stays off here");
        return;
    };
    // The engine maps and patches the image before the title runs: a moment for it to finish.
    std::thread::sleep(Duration::from_secs(3));
    if !vi_game::thread::site_ok(base) {
        ctx.log("the game's code is not the 1.0.2.1 exe this mod knows: the mod stays off");
        return;
    }
    let _ = CTX.set(Ctx { base, size, ..ctx });
    let Some(ctx) = CTX.get() else { return };
    ctx.log(&format!("game image at {base:#x} ({size} bytes)"));
    match vi_game::thread::attach(base, on_game_thread, (info as *const ModInfo).cast_mut().cast()) {
        Ok(how) => ctx.log(&format!("on the game thread ({how:?})")),
        Err(e) => ctx.log(&format!("could not get onto the game thread: {e} (update Julia's Trainer Mod Loader); the mod stays off")),
    }
}

extern "C" fn on_game_thread(p: *mut c_void) {
    if OFF.load(Ordering::Relaxed) {
        return;
    }
    // SAFETY: the `&'static ModInfo` handed to `attach`.
    let info = unsafe { &*(p as *const ModInfo) };
    let Some(ctx) = CTX.get() else { return };
    let r = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| {
        if !STARTED.swap(true, Ordering::Relaxed) {
            (info.start)(ctx);
        }
        (info.tick)(ctx, ctx.started.elapsed().as_millis() as u64);
    }));
    if r.is_err() {
        OFF.store(true, Ordering::Relaxed);
        ctx.log("the mod's code failed; it is off until the game restarts");
    }
}
