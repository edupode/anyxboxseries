//! Quick shower, a mod for Julia's Trainer Mod Loader by edupode: https://github.com/edupode/Xbox-game-trainer
//! When a script starts the player's shower, the durations it passes are cut short. Every call of that task is
//! logged, so a game test tells which number is which. See README.md.

pub mod rules;

use std::panic::{AssertUnwindSafe, catch_unwind};
use std::sync::Mutex;
use std::sync::atomic::{AtomicU32, Ordering};

use rules::{Config, enough_cells, shorten};
use vi_mod_kit::vi_game::site::{self, Site};
use vi_mod_kit::vi_game::{hook, native};
use vi_mod_kit::{Ctx, ModInfo, declare_mod};

declare_mod!(ModInfo { id: "quick-shower", version: env!("CARGO_PKG_VERSION"), start, tick });

/// The handler of the task native scripts call with "shower" (and "bedroom", "handover"): four number cells, then
/// the ped. Its first six bytes (push rsi; push rdi; sub rsp,48h) are moved into the hook's stub.
const TASK_HASH: u64 = 0xD467_5837_367F_B7A5;
pub const TASK: Site = Site { name: "SHOWER_TASK", rva: 0x044B_E0A0, bytes: &[0x56, 0x57, 0x48, 0x83, 0xec, 0x48, 0x83, 0x79, 0x10, 0x00] };
const MOVED: usize = 6;
/// How many calls that are not a shower are logged (to learn the task's other names).
const OTHERS_LOGGED: u32 = 20;

/// The VM's call context as the handler gets it in rcx (see `vi_game::native`).
#[repr(C)]
struct RawCtx {
    args: *mut u64,
    results: *mut u64,
    /// Negative when the VM only asks the handler for its hash.
    arg_cells: i32,
}

static SPEED: AtomicU32 = AtomicU32::new(0);
static OTHERS: AtomicU32 = AtomicU32::new(0);
static NOTES: Mutex<Vec<String>> = Mutex::new(Vec::new());

fn note(s: String) {
    if let Ok(mut n) = NOTES.lock()
        && n.len() < 200
    {
        n.push(s);
    }
}

/// Called by the stub before the handler runs, with the handler's rcx. Never unwinds into the game.
extern "C" fn on_task(ctx: *mut RawCtx) {
    let _ = catch_unwind(AssertUnwindSafe(|| {
        // SAFETY: rcx of a native handler is the VM's call context; its args hold at least the native's cells
        // when arg_cells is not negative (checked), and the handler has not read them yet.
        unsafe { look(ctx) }
    }));
}

unsafe fn look(ctx: *mut RawCtx) {
    if ctx.is_null() {
        return;
    }
    // SAFETY: see on_task.
    let c = unsafe { &*ctx };
    if !enough_cells(c.arg_cells) || c.args.is_null() {
        return;
    }
    // SAFETY: see on_task: the native takes six cells, the first four are numbers.
    let args = unsafe { std::slice::from_raw_parts_mut(c.args, 4) };
    let cells = [args[0], args[1], args[2], args[3]];
    let speed = f32::from_bits(SPEED.load(Ordering::Relaxed));
    match shorten(cells, speed) {
        Some((out, cut)) => {
            args.copy_from_slice(&out);
            note(format!("a shower started: cells {cells:X?} became {out:X?} (cut: {cut:?})"));
        }
        None if OTHERS.fetch_add(1, Ordering::Relaxed) < OTHERS_LOGGED => note(format!("the same task, not a shower: cells {cells:X?}")),
        None => {}
    }
}

fn start(ctx: &Ctx) {
    let cfg = Config::from_ini(&ctx.ini);
    ctx.log(&format!("settings: {cfg:?}"));
    let at = ctx.base + TASK.rva as usize;
    if !site::matches(ctx.base, &TASK) || !native::handler_ok(ctx.base, TASK.rva, TASK_HASH) {
        ctx.log("the shower task's handler differs from 1.0.2.1 (or something else hooked it): showers are left alone");
        return;
    }
    SPEED.store(cfg.speed.to_bits(), Ordering::Relaxed);
    let hook_fn: extern "C" fn(*mut RawCtx) = on_task;
    // SAFETY: the bytes moved are whole, position independent instructions (checked by TASK); the stub keeps rcx for
    // on_task, which takes the same argument as a plain extern "C" fn.
    let done = unsafe { hook::detour(at, MOVED, std::mem::transmute::<extern "C" fn(*mut RawCtx), extern "C" fn()>(hook_fn)) };
    match done {
        Ok(_) => ctx.log("showers are quick"),
        Err(e) => ctx.log(&format!("the shower task could not be hooked: {e}")),
    }
}

fn tick(ctx: &Ctx, _now: u64) {
    let notes = match NOTES.lock() {
        Ok(mut n) if !n.is_empty() => std::mem::take(&mut *n),
        _ => return,
    };
    for n in notes {
        ctx.log(&n);
    }
}
