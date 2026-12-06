//! Who hosts the cheats, held for the whole run, and small safe wrappers around it:
//!
//! - an engine with mod API version 2 (Julia's Launcher 0.3.57 and later) hands its table
//!   (`victory_mod_api::ModApi`) to `victory_mod_init`: its log, its mods folder, its F8 box;
//! - any other VIctory build (loaded from `%LOCALAPPDATA%\victory\mods`, or put in the game by the Xbox Game
//!   Trainer launcher) has none of that: the DLL keeps its own log and folder
//!   (`%LOCALAPPDATA%\XboxGameTrainer`) and draws the page in a window of its own ([`crate::overlay`]).

use std::ffi::{CStr, CString};
use std::io::Write;
use std::path::PathBuf;
use std::sync::{Mutex, OnceLock};

use victory_mod_api::{ModApi, OtherModLine, PageLine};

static API: OnceLock<&'static ModApi> = OnceLock::new();

/// The folder of a run without an engine table: (the folder, its log file).
static ALONE: OnceLock<PathBuf> = OnceLock::new();
static ALONE_LOG: Mutex<Option<std::fs::File>> = Mutex::new(None);

pub(crate) fn set(api: &'static ModApi) {
    let _ = API.set(api);
}

/// A run with no engine table: `dir` keeps the trainer's files, `log` its log.
pub(crate) fn set_alone(dir: PathBuf, log: std::fs::File) {
    let _ = ALONE.set(dir);
    *ALONE_LOG.lock().unwrap_or_else(|e| e.into_inner()) = Some(log);
}

fn api() -> Option<&'static ModApi> {
    API.get().copied()
}

/// True when the page is drawn by the DLL's own window (no engine table).
pub fn alone() -> bool {
    API.get().is_none() && ALONE.get().is_some()
}

/// A line in the engine's log, or in the DLL's own.
pub fn log(text: &str) {
    if let Some(api) = api() {
        let line = CString::new(text.replace('\0', " ")).unwrap_or_default();
        (api.log)(line.as_ptr());
    } else if let Some(file) = ALONE_LOG.lock().unwrap_or_else(|e| e.into_inner()).as_mut() {
        let secs = std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map_or(0, |d| d.as_secs());
        let _ = writeln!(file, "{secs} {text}");
        let _ = file.flush();
    }
}

/// The folder of the trainer's files (`cheats.txt`, `trainer.txt`, `teleports.txt`): the engine's mods folder,
/// or `%LOCALAPPDATA%\XboxGameTrainer` without an engine table.
pub fn mods_dir() -> Option<PathBuf> {
    if let Some(api) = api() {
        if api.mods_dir.is_null() {
            return None;
        }
        // SAFETY: the engine's NUL-terminated string, alive for the whole run.
        return Some(PathBuf::from(unsafe { CStr::from_ptr(api.mods_dir) }.to_string_lossy().into_owned()));
    }
    ALONE.get().cloned()
}

pub fn page_open(open: bool) {
    if let Some(api) = api() {
        (api.page_open)(open);
    } else if alone() {
        crate::overlay::set_open(open);
    }
}

pub fn close_settings() {
    if let Some(api) = api() {
        (api.close_settings)();
    }
}

/// The page's lines to the engine (or to the DLL's own window), shown while the page is open.
pub fn show(lines: &[crate::ui::Line]) {
    let Some(api) = api() else {
        if alone() {
            crate::overlay::show(lines);
        }
        return;
    };
    let tones: Vec<Vec<u8>> = lines.iter().map(|l| l.fg.iter().map(|&t| t as u8).collect()).collect();
    let out: Vec<PageLine> = lines
        .iter()
        .zip(&tones)
        .map(|(l, t)| PageLine { text: l.text.as_ptr(), len: l.text.len().min(t.len()), tones: t.as_ptr(), bg: l.bg as u8 })
        .collect();
    (api.show_page)(out.as_ptr(), out.len());
}

/// The lines other mods added: (name, Some(on) for a switch or None for an action).
pub fn other_mod_lines() -> Vec<(String, Option<bool>)> {
    let Some(api) = api() else { return Vec::new() };
    let mut out = Vec::new();
    for i in 0..256 {
        let mut line = OtherModLine::default();
        if !(api.other_mod_line)(i, &mut line) {
            break;
        }
        let end = line.label.iter().position(|&b| b == 0).unwrap_or(line.label.len());
        let name = String::from_utf8_lossy(&line.label[..end]).into_owned();
        out.push((name, line.switch.then_some(line.on)));
    }
    out
}

pub fn other_mod_run(i: usize) {
    if let Some(api) = api() {
        (api.other_mod_run)(i);
    }
}
