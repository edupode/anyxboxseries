//! What writes a value: the processor's debug registers watch up to four places (as a debugger's data
//! breakpoints), and each instruction of the title that writes one is noted with its registers and the
//! return addresses on its stack (`W` on a kept value in the F8 menu, or [`watch`]).
//!
//! The money a menu shows is often a copy: writing it changes nothing. The instruction that writes the
//! copy read the real value just before, from a place its registers name; the log gives them, and the
//! instruction's offset in the title's image, which stays the same from one game to the next.
//!
//! A data breakpoint stops the thread after the write (EXCEPTION_SINGLE_STEP); the handler notes it and
//! lets the thread go on. Threads started after a watch began get it at the next pass (every 3 s).

use std::ffi::c_void;
use std::sync::atomic::{AtomicBool, AtomicU64, AtomicUsize, Ordering};
use std::sync::Mutex;

use windows_sys::Win32::Foundation::{CloseHandle, EXCEPTION_SINGLE_STEP, INVALID_HANDLE_VALUE};
use windows_sys::Win32::System::Diagnostics::Debug::{
    AddVectoredExceptionHandler, CONTEXT, CONTEXT_DEBUG_REGISTERS_AMD64, EXCEPTION_CONTINUE_EXECUTION,
    EXCEPTION_CONTINUE_SEARCH, EXCEPTION_POINTERS, GetThreadContext, ReadProcessMemory, SetThreadContext,
};
use windows_sys::Win32::System::Diagnostics::ToolHelp::{
    CreateToolhelp32Snapshot, TH32CS_SNAPTHREAD, THREADENTRY32, Thread32First, Thread32Next,
};
use windows_sys::Win32::System::Threading::{
    GetCurrentProcess, GetCurrentProcessId, GetCurrentThreadId, OpenThread, ResumeThread, SuspendThread,
    THREAD_GET_CONTEXT, THREAD_SET_CONTEXT, THREAD_SUSPEND_RESUME,
};

/// What a watch stops on.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum On {
    /// Writes.
    Write,
    /// Reads and writes.
    Access,
    /// An instruction run (its address is the place; length 1): which functions a `call reg` reaches,
    /// with [`watch_exec`] naming the register.
    Execute,
}

/// One instruction seen writing (or reading) a watched place.
#[derive(Clone, Copy)]
pub struct Hit {
    /// The instruction after the one that wrote (a data breakpoint stops after it).
    pub rip: u64,
    pub count: u64,
    /// The watched place (0-3).
    pub slot: u8,
    /// rax, rcx, rdx, rbx, rsp, rbp, rsi, rdi, r8-r15 at the first hit.
    pub regs: [u64; 16],
    /// The eight bytes each register names, when it names readable memory.
    pub at_regs: [Option<u64>; 16],
    /// The value at the watched place just after.
    pub value: u64,
    /// For an instruction watched: the register [`watch_exec`] named (a call's target), else 0. Hits are
    /// told apart by it.
    pub key: u64,
    /// For an instruction watch: the eight words `[rcx]` names (a native call's arguments: its context
    /// holds a pointer to them first).
    pub args: [u64; WORDS],
    /// The first 48 words of the stack.
    pub stack: [u64; 160],
    pub logged: bool,
}

const HITS: usize = 1024;
/// The words an instruction watch notes (32: a whole 0xD8-byte record, for `watch_dump`).
pub const WORDS: usize = 32;
/// `ARG_OFF` for "the words at the register itself" (`watch_dump`), not at the pointer it holds.
const AT_REGISTER: u64 = u64::MAX;

struct Book {
    hits: [Option<Hit>; HITS],
    /// Hits not noted because the book was full or busy.
    lost: u64,
}

static BOOK: Mutex<Book> = Mutex::new(Book { hits: [None; HITS], lost: 0 });
static BUSY: AtomicBool = AtomicBool::new(false);
/// The places watched (0: none) and their lengths.
static PLACES: [AtomicUsize; 4] = [const { AtomicUsize::new(0) }; 4];
static LENGTHS: [AtomicUsize; 4] = [const { AtomicUsize::new(0) }; 4];
static DR7: AtomicU64 = AtomicU64::new(0);
static ON: AtomicBool = AtomicBool::new(false);
/// A watch ran in this process: single steps with DR6's bits set are ours from then on.
static INSTALLED: AtomicBool = AtomicBool::new(false);
/// Changes each time the places change: the pass that sets threads stops when it is not its own.
static GENERATION: AtomicU64 = AtomicU64::new(0);
static TOTAL: AtomicU64 = AtomicU64::new(0);
/// Passes that set the threads' registers, all watches together.
static PASSES: AtomicU64 = AtomicU64::new(0);
/// The register an instruction watch keys its hits by (16: none).
static KEY_REG: AtomicUsize = AtomicUsize::new(16);
/// The watch is on instructions: the resume flag must be set to run the one stopped on.
static EXEC: AtomicBool = AtomicBool::new(false);
/// For an instruction watch: the eight words noted are at `[reg + off]` (default `[rcx + 0]`: a native
/// call's arguments; `[rsp + 0xb0]` after the interpreter's `call r15`: its return value).
static ARG_REG: AtomicUsize = AtomicUsize::new(1);
static ARG_OFF: AtomicU64 = AtomicU64::new(0);
/// Only hits leaving this whole number in the place are noted (bit 32 set: a value is wanted).
static WANT: AtomicU64 = AtomicU64::new(0);

fn read_u64(at: u64) -> Option<u64> {
    let mut b = [0u8; 8];
    let mut n = 0;
    // SAFETY: our own process; the call checks the pages instead of faulting.
    let ok = unsafe { ReadProcessMemory(GetCurrentProcess(), at as *const c_void, b.as_mut_ptr().cast(), 8, &mut n) } != 0;
    (ok && n == 8).then(|| u64::from_le_bytes(b))
}

/// Register `i` of `c` in CONTEXT order (rax, rcx, rdx, rbx, rsp, rbp, rsi, rdi, r8-r15); 0 past them.
fn reg(c: &CONTEXT, i: usize) -> u64 {
    match i {
            0 => c.Rax,
            1 => c.Rcx,
            2 => c.Rdx,
            3 => c.Rbx,
            4 => c.Rsp,
            5 => c.Rbp,
            6 => c.Rsi,
            7 => c.Rdi,
            8 => c.R8,
            9 => c.R9,
            10 => c.R10,
            11 => c.R11,
            12 => c.R12,
            13 => c.R13,
            14 => c.R14,
            15 => c.R15,
            _ => 0,
        }
}

unsafe extern "system" fn on_step(info: *mut EXCEPTION_POINTERS) -> i32 {
    // SAFETY: the system passes the exception being dispatched.
    let (record, context) = unsafe { (&*(*info).ExceptionRecord, &mut *(*info).ContextRecord) };
    if record.ExceptionCode != EXCEPTION_SINGLE_STEP || !INSTALLED.load(Ordering::Relaxed) {
        return EXCEPTION_CONTINUE_SEARCH;
    }
    let mut fired = context.Dr6 & 0xf;
    if fired == 0 && EXEC.load(Ordering::Relaxed) {
        // An instruction breakpoint DR6 did not name (seen in a game: left alone, it ended it): ours when the
        // thread stopped on a watched instruction.
        if let Some(i) = PLACES.iter().position(|p| p.load(Ordering::Relaxed) as u64 == context.Rip && context.Rip != 0) {
            fired = 1 << i;
        }
    }
    if fired == 0 {
        return EXCEPTION_CONTINUE_SEARCH;
    }
    if !ON.load(Ordering::Relaxed) {
        // A watch that just stopped: this thread still had its registers (the pass that clears them has not
        // reached it). Cleared here, and the thread goes on; left to the next handler, it ended the game.
        context.Dr6 &= !0xf;
        context.Dr7 &= !0xff;
        context.Dr0 = 0;
        context.Dr1 = 0;
        context.Dr2 = 0;
        context.Dr3 = 0;
        return EXCEPTION_CONTINUE_EXECUTION;
    }
    // Ours: noted, and the thread goes on (DR6's bits are sticky: cleared here).
    context.Dr6 &= !0xf;
    if EXEC.load(Ordering::Relaxed) {
        // An instruction breakpoint is a fault: without the resume flag the instruction stops it again.
        context.EFlags |= 0x10000;
    }
    TOTAL.fetch_add(1, Ordering::Relaxed);
    let slot = fired.trailing_zeros() as u8;
    let rip = context.Rip;
    let key = reg(context, KEY_REG.load(Ordering::Relaxed));
    let exec = EXEC.load(Ordering::Relaxed);
    let mut args = [0u64; WORDS];
    let off = ARG_OFF.load(Ordering::Relaxed);
    let base = reg(context, ARG_REG.load(Ordering::Relaxed)).wrapping_add(if off == AT_REGISTER { 0 } else { off });
    let start = if off == AT_REGISTER { Some(base) } else { read_u64(base) };
    if exec && let Some(p) = start {
        for (i, a) in args.iter_mut().enumerate() {
            *a = read_u64(p + 8 * i as u64).unwrap_or(0);
        }
    }
    let want = WANT.load(Ordering::Relaxed);
    if want >> 32 != 0 {
        if exec {
            // On an instruction: only the calls given the value among their arguments, or a pointer to it (a
            // native that answers through a pointer argument, read after the call).
            let wanted = |a: u64| a as u32 == want as u32;
            let named = |a: u64| a > 0x10000 && read_u64(a).is_some_and(wanted);
            if !args.iter().any(|&a| wanted(a) || named(a)) {
                return EXCEPTION_CONTINUE_EXECUTION;
            }
        } else {
            let place = PLACES[usize::from(slot)].load(Ordering::Relaxed) as u64;
            if read_u64(place).is_none_or(|v| v as u32 != want as u32) {
                return EXCEPTION_CONTINUE_EXECUTION;
            }
        }
    }
    // After a call (`[rsp + off]` read, off != 0): each value a native returns is a hit of its own, to see which
    // native's answer changed when the game did (health after eating).
    let by_value = exec && !matches!(ARG_OFF.load(Ordering::Relaxed), 0 | AT_REGISTER);
    // Never wait in a handler: a thread already noting a hit wins, this one is counted as lost.
    if BUSY.swap(true, Ordering::Acquire) {
        return EXCEPTION_CONTINUE_EXECUTION;
    }
    if let Ok(mut book) = BOOK.try_lock() {
        if let Some(h) = book.hits.iter_mut().flatten().find(|h| h.rip == rip && h.slot == slot && h.key == key) {
            h.count += 1;
            if by_value && h.args[1] != args[0] {
                // One line per native: the first answer stays in args[0], the last in args[1], the changes in
                // args[2] (logged when the watch stops).
                h.args[1] = args[0];
                h.args[2] += 1;
            }
        } else if let Some(free) = book.hits.iter_mut().find(|h| h.is_none()) {
            let c = &*context;
            let regs = [c.Rax, c.Rcx, c.Rdx, c.Rbx, c.Rsp, c.Rbp, c.Rsi, c.Rdi, c.R8, c.R9, c.R10, c.R11, c.R12, c.R13, c.R14, c.R15];
            let mut stack = [0u64; 160];
            for (i, s) in stack.iter_mut().enumerate() {
                *s = read_u64(c.Rsp + 8 * i as u64).unwrap_or(0);
            }
            let place = PLACES[usize::from(slot)].load(Ordering::Relaxed) as u64;
            *free = Some(Hit {
                rip,
                count: 1,
                slot,
                regs,
                at_regs: regs.map(|r| if r > 0x10000 { read_u64(r) } else { None }),
                value: read_u64(place).unwrap_or(0),
                key,
                args: if by_value {
                    let mut a = args;
                    a[1] = args[0];
                    a[2] = 0;
                    a
                } else {
                    args
                },
                stack,
                logged: false,
            });
        } else {
            book.lost += 1;
        }
    }
    BUSY.store(false, Ordering::Release);
    EXCEPTION_CONTINUE_EXECUTION
}

fn install() {
    static ONCE: std::sync::Once = std::sync::Once::new();
    // SAFETY: the handler only reads the exception and our own memory, and never waits.
    ONCE.call_once(|| unsafe {
        AddVectoredExceptionHandler(1, Some(on_step));
    });
    INSTALLED.store(true, Ordering::Release);
}

/// DR7 for `places`: each enabled locally, stopping on `on`, with its length (1, 2, 4 or 8 bytes).
fn dr7(places: &[(usize, usize)], on: On) -> u64 {
    let mut v = 0u64;
    for (i, &(_, len)) in places.iter().enumerate().take(4) {
        let rw = match on {
            On::Write => 0b01,
            On::Access => 0b11,
            On::Execute => 0b00,
        };
        let ln = match len {
            _ if on == On::Execute => 0b00,
            1 => 0b00,
            2 => 0b01,
            8 => 0b10,
            _ => 0b11,
        };
        v |= 1 << (2 * i);
        v |= (rw | ln << 2) << (16 + 4 * i);
    }
    v
}

#[repr(C, align(16))]
struct Aligned(CONTEXT);

/// Sets the debug registers of every thread of the process but the caller's. Nothing is allocated while a
/// thread is stopped: it may hold the heap's lock.
fn set_threads(generation: u64) -> usize {
    let mut ids = Vec::with_capacity(512);
    // SAFETY: a snapshot of our own process's threads, walked with a sized entry and closed.
    unsafe {
        let snap = CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD, 0);
        if snap == INVALID_HANDLE_VALUE {
            return 0;
        }
        let mut e: THREADENTRY32 = std::mem::zeroed();
        e.dwSize = size_of::<THREADENTRY32>() as u32;
        let pid = GetCurrentProcessId();
        let mut ok = Thread32First(snap, &mut e) != 0;
        while ok {
            if e.th32OwnerProcessID == pid {
                ids.push(e.th32ThreadID);
            }
            ok = Thread32Next(snap, &mut e) != 0;
        }
        CloseHandle(snap);
    }
    let me = unsafe { GetCurrentThreadId() };
    let places: [u64; 4] = std::array::from_fn(|i| PLACES[i].load(Ordering::Relaxed) as u64);
    let dr7 = DR7.load(Ordering::Relaxed);
    let mut set = 0;
    for id in ids {
        if id == me || GENERATION.load(Ordering::Relaxed) != generation {
            continue;
        }
        // SAFETY: a thread of our own process, stopped while its context is changed, and let go again.
        unsafe {
            let h = OpenThread(THREAD_GET_CONTEXT | THREAD_SET_CONTEXT | THREAD_SUSPEND_RESUME, 0, id);
            if h.is_null() {
                continue;
            }
            if SuspendThread(h) != u32::MAX {
                // GetThreadContext wants it 16-byte aligned; windows-sys's CONTEXT is not.
                let mut boxed: Aligned = std::mem::zeroed();
                let c = &mut boxed.0;
                c.ContextFlags = CONTEXT_DEBUG_REGISTERS_AMD64;
                if GetThreadContext(h, c) != 0 {
                    c.Dr0 = places[0];
                    c.Dr1 = places[1];
                    c.Dr2 = places[2];
                    c.Dr3 = places[3];
                    c.Dr6 = 0;
                    c.Dr7 = dr7;
                    if SetThreadContext(h, c) != 0 {
                        set += 1;
                    }
                }
                ResumeThread(h);
            }
            CloseHandle(h);
        }
    }
    set
}

/// Watches up to four places (address, length 1/2/4/8, aligned to it) for writes or any access, in every
/// thread; replaces the places watched before. Hits are logged as they come ([`hits`] lists them).
pub fn watch(places: &[(usize, usize)], on: On) {
    watch_for(places, on, None);
}

/// The register names [`watch_exec`] takes, in CONTEXT order.
pub const REGISTERS: [&str; 16] = ["rax", "rcx", "rdx", "rbx", "rsp", "rbp", "rsi", "rdi", "r8", "r9", "r10", "r11", "r12", "r13", "r14", "r15"];

/// Watches an instruction run (up to four): each different value of register `key` (a `call r15`'s
/// target) is a hit of its own, logged once with the registers.
pub fn watch_exec(places: &[usize], key: Option<usize>) {
    watch_exec_for(places, key, None);
}

/// As [`watch_exec`], noting only the runs where one of the eight words `[rcx]` names holds `value` (low 32
/// bits): the native calls given that number.
pub fn watch_exec_for(places: &[usize], key: Option<usize>, value: Option<i64>) {
    watch_exec_at(places, key, value, 1, 0);
}

/// An instruction watched as it runs, keyed by register `reg`, noting the 32 words that register points at (a
/// record a call is given): the watch file's `trainer watchdump <offset> <register>`.
pub fn watch_dump(place: usize, reg: usize) {
    watch_exec_at(&[place], Some(reg), None, reg, AT_REGISTER);
}

/// As [`watch_exec_for`], the eight words read at `[register arg_reg + arg_off]`.
pub fn watch_exec_at(places: &[usize], key: Option<usize>, value: Option<i64>, arg_reg: usize, arg_off: u64) {
    ARG_REG.store(arg_reg.min(16), Ordering::Relaxed);
    ARG_OFF.store(arg_off, Ordering::Relaxed);
    KEY_REG.store(key.unwrap_or(16).min(16), Ordering::Relaxed);
    let places: Vec<(usize, usize)> = places.iter().map(|&a| (a, 1)).collect();
    watch_for(&places, On::Execute, value);
}

/// As [`watch`], noting only the hits that leave `value` (a whole number, its low 32 bits) in the place.
pub fn watch_for(places: &[(usize, usize)], on: On, value: Option<i64>) {
    install();
    EXEC.store(on == On::Execute, Ordering::Relaxed);
    if on != On::Execute {
        KEY_REG.store(16, Ordering::Relaxed);
    }
    WANT.store(value.map_or(0, |v| 1 << 32 | u64::from(v as u32)), Ordering::Relaxed);
    let places: Vec<(usize, usize)> = places.iter().copied().filter(|&(a, l)| a != 0 && a % l.max(1) == 0).take(4).collect();
    for i in 0..4 {
        let (a, l) = places.get(i).copied().unwrap_or((0, 0));
        PLACES[i].store(a, Ordering::Relaxed);
        LENGTHS[i].store(l, Ordering::Relaxed);
    }
    DR7.store(dr7(&places, on), Ordering::Relaxed);
    {
        // Cleared in place: a new book of 1024 hits would be built on this thread's stack first.
        let mut book = BOOK.lock().unwrap_or_else(|e| e.into_inner());
        book.hits.iter_mut().for_each(|h| *h = None);
        book.lost = 0;
    }
    TOTAL.store(0, Ordering::Relaxed);
    ON.store(!places.is_empty(), Ordering::Release);
    let generation = GENERATION.fetch_add(1, Ordering::AcqRel) + 1;
    let (base, size) = crate::cheats::image();
    let shown = move |a: u64| {
        if (base as u64..(base + size) as u64).contains(&a) { format!("image+{:#x}", a - base as u64) } else { format!("{a:#x}") }
    };
    let listed: Vec<String> = places.iter().map(|&(a, l)| format!("{}({l})", shown(a as u64))).collect();
    tracing::warn!(?on, places = ?listed, ?value, "cheats watch: watching with the debug registers");
    let _ = std::thread::Builder::new().name("cheats debug watch".into()).spawn(move || {
        let mut pass = 0u64;
        loop {
            if GENERATION.load(Ordering::Acquire) != generation {
                return;
            }
            if pass.is_multiple_of(6) {
                let n = set_threads(generation);
                PASSES.fetch_add(1, Ordering::Release);
                if pass == 0 {
                    tracing::warn!(threads = n, "cheats watch: debug registers set");
                }
            }
            pass += 1;
            std::thread::sleep(std::time::Duration::from_millis(500));
            if GENERATION.load(Ordering::Acquire) != generation {
                return;
            }
            let new: Vec<Hit> = {
                let mut book = BOOK.lock().unwrap_or_else(|e| e.into_inner());
                book.hits.iter_mut().flatten().filter(|h| !h.logged).map(|h| {
                    h.logged = true;
                    *h
                }).collect()
            };
            for h in new {
                const NAMES: [&str; 16] = ["rax", "rcx", "rdx", "rbx", "rsp", "rbp", "rsi", "rdi", "r8", "r9", "r10", "r11", "r12", "r13", "r14", "r15"];
                let regs: Vec<String> = NAMES.iter().zip(h.regs.iter().zip(h.at_regs)).map(|(n, (r, at))| match at {
                    Some(v) => format!("{n}={r:#x}[{v:#x}]"),
                    None => format!("{n}={r:#x}"),
                }).collect();
                let back: Vec<String> = h.stack.iter().enumerate().filter(|&(_, &s)| (base as u64..(base + size) as u64).contains(&s)).map(|(i, &s)| format!("+{:#x}:{}", i * 8, shown(s))).collect();
                let at = PLACES[usize::from(h.slot)].load(Ordering::Relaxed) as u64;
                if EXEC.load(Ordering::Relaxed) {
                    let args: Vec<String> = h.args.iter().map(|a| format!("{a:#x}")).collect();
                    tracing::warn!("cheats watch: {} ran, key {} args [{}] | {} | stack {}", shown(h.rip), shown(h.key), args.join(" "), regs.join(" "), back.join(" "));
                } else {
                    tracing::warn!(
                        "cheats watch: {} wrote {} (now {:#x} = {}) | {} | stack {}",
                        shown(h.rip),
                        shown(at),
                        h.value,
                        h.value as u32 as i32,
                        regs.join(" "),
                        back.join(" ")
                    );
                }
            }
            if pass.is_multiple_of(20) {
                let book = BOOK.lock().unwrap_or_else(|e| e.into_inner());
                let counts: Vec<String> = book.hits.iter().flatten().map(|h| if h.key != 0 { format!("{}x{}", shown(h.key), h.count) } else { format!("{}x{}", shown(h.rip), h.count) }).collect();
                if !counts.is_empty() {
                    tracing::warn!(total = TOTAL.load(Ordering::Relaxed), lost = book.lost, "cheats watch: counts {}", counts.join(" "));
                }
            }
        }
    });
}

/// Stops watching: the debug registers of every thread are cleared.
pub fn stop() {
    if !ON.swap(false, Ordering::AcqRel) {
        return;
    }
    for i in 0..4 {
        PLACES[i].store(0, Ordering::Relaxed);
    }
    DR7.store(0, Ordering::Relaxed);
    let generation = GENERATION.fetch_add(1, Ordering::AcqRel) + 1;
    let by_value = EXEC.load(Ordering::Relaxed) && !matches!(ARG_OFF.load(Ordering::Relaxed), 0 | AT_REGISTER);
    let _ = std::thread::Builder::new().name("cheats debug watch off".into()).spawn(move || {
        set_threads(generation);
        tracing::warn!("cheats watch: stopped");
        if by_value {
            // Each native's first and last answer and how often it changed.
            let (base, _) = crate::cheats::image();
            let book = BOOK.lock().unwrap_or_else(|e| e.into_inner());
            for h in book.hits.iter().flatten() {
                tracing::warn!(
                    "cheats watch: answers image+{:#x} first {:#x} last {:#x} changes {} calls {}",
                    h.key.wrapping_sub(base as u64),
                    h.args[0],
                    h.args[1],
                    h.args[2],
                    h.count
                );
            }
        }
    });
}

/// Diagnostics: watches started from a file (`VICTORY_CHEATS_WATCH_FILE`), read twice a second and emptied
/// after: `watch <address hex> <length> write|access [value]` or `stop`. For places no search finds (a
/// script's stack, a structure's field the log named).
pub fn commands() {
    static STARTED: AtomicBool = AtomicBool::new(false);
    let Some(path) = std::env::var_os("VICTORY_CHEATS_WATCH_FILE") else { return };
    if STARTED.swap(true, Ordering::AcqRel) {
        return;
    }
    let _ = std::thread::Builder::new().name("cheats watch commands".into()).spawn(move || loop {
        std::thread::sleep(std::time::Duration::from_millis(500));
        let Ok(text) = std::fs::read_to_string(&path) else { continue };
        if text.trim().is_empty() {
            continue;
        }
        let _ = std::fs::write(&path, "");
        for line in text.lines() {
            let w: Vec<&str> = line.split_whitespace().collect();
            match w.as_slice() {
                ["stop", ..] => stop(),
                // The F8 menu's search, without its keys: `search whole|decimal <v>`, `narrow <v>|changed|
                // unchanged|up|down`, `list`, `set <address> whole|decimal <v>`, `freeze <address> whole|decimal <v>`,
                // `unfreeze`. Each search's result is logged (`cheats cmd:`).
                ["search", kind, v] => {
                    if let (Some(kind), Ok(v)) = (kind_named(kind), v.parse::<f64>()) {
                        crate::cheats::first(kind, v);
                        log_search_when_done();
                    }
                }
                ["search", kind, lo, hi] => {
                    if let (Some(kind), Ok(lo), Ok(hi)) = (kind_named(kind), lo.parse::<f64>(), hi.parse::<f64>()) {
                        crate::cheats::first_range(kind, lo, hi);
                        log_search_when_done();
                    }
                }
                ["narrow", how] => {
                    let how = match *how {
                        "changed" => Some(crate::cheats::Narrow::Changed),
                        "unchanged" => Some(crate::cheats::Narrow::Unchanged),
                        "up" => Some(crate::cheats::Narrow::Up),
                        "down" => Some(crate::cheats::Narrow::Down),
                        v => v.parse::<f64>().ok().map(crate::cheats::Narrow::Equal),
                    };
                    if let Some(how) = how {
                        crate::cheats::narrow(how);
                        log_search_when_done();
                    }
                }
                ["list", ..] => log_search_when_done(),
                ["set", at, kind, v] | ["freeze", at, kind, v] => {
                    let at = usize::from_str_radix(at.trim_start_matches("0x"), 16).ok();
                    if let (Some(at), Some(kind), Ok(v)) = (at, kind_named(kind), v.parse::<f64>()) {
                        let raw = kind.raw(v);
                        crate::cheats::write(at, &raw.to_le_bytes());
                        if w[0] == "freeze" {
                            crate::cheats::kept().push(crate::cheats::Kept { at, kind, frozen: Some(raw) });
                        }
                        tracing::warn!("cheats cmd: {} {at:#x} = {v}", w[0]);
                    }
                }
                // `ptrscan <address> [depth] [max offset hex]`: paths from the image to the address, logged.
                ["ptrscan", at, rest @ ..] => {
                    let at = usize::from_str_radix(at.trim_start_matches("0x"), 16).ok();
                    let depth = rest.first().and_then(|d| d.parse::<usize>().ok()).unwrap_or(4).clamp(1, 6);
                    let off = rest.get(1).and_then(|o| usize::from_str_radix(o.trim_start_matches("0x"), 16).ok()).unwrap_or(0x400);
                    if let Some(at) = at {
                        let _ = std::thread::Builder::new().name("cheats ptrscan".into()).spawn(move || pointer_scan(at, depth, off));
                    }
                }
                // `trainer <switch> on|off`, `trainer heal`, `trainer wanted <n>`, `trainer run <x>`,
                // `trainer weapons`, `trainer`: the trainer (`crate::trainer`), as F8 runs it; the answer is logged.
                ["trainer", rest @ ..] => {
                    let answer = crate::trainer::command(rest);
                    tracing::warn!("cheats cmd: {answer}");
                }
                // `cheat <first word of its name> on|off|<value>`: a line of the cheats table, as F8 runs it.
                ["cheat", name, what] => {
                    // `_` stands for a space: `cheat vida_infinita on`.
                    let name = name.to_ascii_uppercase().replace('_', " ");
                    let mut table = crate::cheats::table();
                    if let Some(c) = table.iter_mut().find(|c| c.name.starts_with(&name)) {
                        let at = c.path.resolve();
                        match *what {
                            "off" => c.frozen = None,
                            "on" => c.frozen = c.value.map(|v| c.kind.raw(v)).or_else(|| at.and_then(|a| crate::cheats::get(a, c.kind))),
                            v => {
                                if let (Ok(v), Some(a)) = (v.parse::<f64>(), at) {
                                    crate::cheats::put(a, c.kind, c.kind.raw(v));
                                }
                            }
                        }
                        tracing::warn!("cheats cmd: cheat {} {what}: at {:x?}, frozen {}", c.name, at, c.frozen.is_some());
                    } else {
                        tracing::warn!("cheats cmd: no cheat named {name}");
                    }
                }
                ["unfreeze", ..] => {
                    crate::cheats::kept().clear();
                    tracing::warn!("cheats cmd: nothing frozen");
                }
                ["exec", rest @ ..] => {
                    // `exec <address hex> [register]`: which values the register takes there (a call's target).
                    let at = rest.first().and_then(|a| usize::from_str_radix(a.trim_start_matches("0x"), 16).ok());
                    let key = rest.get(1).and_then(|r| REGISTERS.iter().position(|n| n == r));
                    let value = rest.get(2).and_then(|v| v.parse::<i64>().ok());
                    // Then where the eight words are: `rsp+b0` (the interpreter's call's return value).
                    let (arg_reg, arg_off) = rest
                        .get(3)
                        .and_then(|w| {
                            let (r, o) = w.split_once('+').unwrap_or((w, "0"));
                            Some((REGISTERS.iter().position(|n| *n == r)?, u64::from_str_radix(o.trim_start_matches("0x"), 16).ok()?))
                        })
                        .unwrap_or((1, 0));
                    if let Some(at) = at {
                        watch_exec_at(&[at], key, value, arg_reg, arg_off);
                    }
                }
                ["watch", rest @ ..] => {
                    // Up to four `address length` pairs, then the kind, then a value.
                    let mut places = Vec::new();
                    let mut i = 0;
                    while i + 1 < rest.len() {
                        let (Ok(a), Ok(l)) = (usize::from_str_radix(rest[i].trim_start_matches("0x"), 16), rest[i + 1].parse::<usize>()) else { break };
                        places.push((a, l));
                        i += 2;
                    }
                    let on = if rest.get(i) == Some(&"access") { On::Access } else { On::Write };
                    let value = rest.get(i + 1).and_then(|v| v.parse::<i64>().ok());
                    watch_for(&places, on, value);
                }
                _ => tracing::warn!(line, "cheats watch: command not understood"),
            }
        }
    });
}

/// Every 8-byte aligned word of the title's writable memory that points into `[t - off, t]`, for each target
/// `t`: (where the word is, which target, the offset added). One pass over memory for all targets.
fn words_pointing_near(targets: &[usize], off: usize, cap: usize) -> Vec<(usize, usize, usize)> {
    let mut sorted: Vec<usize> = targets.to_vec();
    sorted.sort_unstable();
    sorted.dedup();
    let regions = crate::cheats::title_regions();
    let next = AtomicUsize::new(0);
    let out = Mutex::new(Vec::new());
    let threads = std::thread::available_parallelism().map_or(4, |n| n.get()).clamp(2, 8);
    std::thread::scope(|scope| {
        for _ in 0..threads {
            scope.spawn(|| {
                let mut buffer = vec![0u8; 4 << 20];
                let mut mine = Vec::new();
                loop {
                    let i = next.fetch_add(1, Ordering::Relaxed);
                    let Some(&(start, len)) = regions.get(i) else { break };
                    let mut at = 0;
                    while at < len {
                        let n = (len - at).min(buffer.len());
                        if crate::cheats::read(start + at, &mut buffer[..n]) {
                            for (j, c) in buffer[..n].chunks_exact(8).enumerate() {
                                let v = u64::from_le_bytes([c[0], c[1], c[2], c[3], c[4], c[5], c[6], c[7]]) as usize;
                                if v < 0x10000 {
                                    continue;
                                }
                                // The first target at or above v, within `off`.
                                let k = sorted.partition_point(|&t| t < v);
                                if let Some(&t) = sorted.get(k)
                                    && t - v <= off
                                {
                                    mine.push((start + at + j * 8, t, t - v));
                                }
                            }
                        }
                        at += n;
                    }
                    if mine.len() > cap {
                        break;
                    }
                }
                out.lock().unwrap_or_else(|e| e.into_inner()).extend(mine);
            });
        }
    });
    let mut v = out.into_inner().unwrap_or_else(|e| e.into_inner());
    v.truncate(cap);
    v
}

/// A pointer scan, as memory editors do: paths `[[image+a]+b]+c` that end at `target`, found backwards (words
/// pointing at most `off` below the target, then words pointing near those, ...) up to `depth` reads. Paths
/// that start in the title's image are logged (`cheats ptrscan:`): they hold from one game to the next.
fn pointer_scan(target: usize, depth: usize, off: usize) {
    let (base, size) = crate::cheats::image();
    let in_image = |a: usize| (base..base + size).contains(&a);
    // Each node: an address and how to get from it to the target (offsets after each read).
    let mut level: Vec<(usize, Vec<usize>)> = vec![(target, Vec::new())];
    let mut found = 0;
    for d in 0..depth {
        let targets: Vec<usize> = level.iter().map(|n| n.0).collect();
        let began = std::time::Instant::now();
        let words = words_pointing_near(&targets, off, 200_000);
        let paths: std::collections::HashMap<usize, &Vec<usize>> = level.iter().map(|n| (n.0, &n.1)).collect();
        let mut next = Vec::new();
        for (at, t, o) in words {
            let Some(path) = paths.get(&t) else { continue };
            let mut p = vec![o];
            p.extend(path.iter().copied());
            if in_image(at) {
                let mut text = format!("image+{:x}", at - base);
                for o in &p {
                    text = format!("[{text}]+{o:x}");
                }
                if found < 200 {
                    tracing::warn!("cheats ptrscan: {text}");
                }
                found += 1;
            } else if d + 1 < depth {
                next.push((at, p));
            }
        }
        tracing::warn!(depth = d + 1, nodes = next.len(), found, ms = began.elapsed().as_millis() as u64, "cheats ptrscan: level done");
        // Keep the search bounded: the nearest offsets first.
        next.sort_by_key(|n| n.1.iter().sum::<usize>());
        next.truncate(5_000);
        level = next;
        if level.is_empty() {
            break;
        }
    }
    tracing::warn!(found, "cheats ptrscan: done");
}

fn kind_named(name: &str) -> Option<crate::cheats::Kind> {
    match name {
        "whole" | "int" => Some(crate::cheats::Kind::Whole),
        "decimal" | "float" => Some(crate::cheats::Kind::Decimal),
        _ => None,
    }
}

/// Logs the search's places (up to 40, with their values now) once it has finished.
fn log_search_when_done() {
    let _ = std::thread::Builder::new().name("cheats cmd log".into()).spawn(|| {
        let s = crate::cheats::search();
        // The search thread sets `running` itself: give it a moment to start.
        std::thread::sleep(std::time::Duration::from_millis(300));
        while s.running.load(Ordering::Acquire) {
            std::thread::sleep(std::time::Duration::from_millis(200));
        }
        let found = s.found.lock().unwrap_or_else(|e| e.into_inner());
        let (base, size) = crate::cheats::image();
        let shown: Vec<String> = found
            .at
            .iter()
            .take(40)
            .map(|&a| {
                let v = crate::cheats::now(a).map_or("?".to_owned(), |r| found.kind.map_or(String::new(), |k| k.shown(r)));
                if (base..base + size).contains(&a) { format!("image+{:#x}={v}", a - base) } else { format!("{a:#x}={v}") }
            })
            .collect();
        tracing::warn!(places = found.at.len(), too_many = found.too_many, "cheats cmd: {}", shown.join(" "));
    });
}

/// Whether places are watched now.
pub fn watching() -> bool {
    ON.load(Ordering::Relaxed)
}

/// The instructions seen so far and how often each hit, with the total.
pub fn hits() -> (u64, Vec<(u64, u64)>) {
    let book = BOOK.lock().unwrap_or_else(|e| e.into_inner());
    (TOTAL.load(Ordering::Relaxed), book.hits.iter().flatten().map(|h| (h.rip, h.count)).collect())
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn dr7_enables_each_place_with_its_kind_and_length() {
        assert_eq!(dr7(&[(0x1000, 4)], On::Write), 1 | (0b1101 << 16));
        assert_eq!(dr7(&[(0x1000, 4), (0x2000, 8)], On::Access), 1 | 4 | (0b1111 << 16) | (0b1011 << 20));
        assert_eq!(dr7(&[(0x1000, 1)], On::Execute), 1);
    }

    /// The watch is the process's: its tests take turns.
    static ONE_AT_A_TIME: Mutex<()> = Mutex::new(());

    #[test]
    fn a_write_from_another_thread_is_caught() {
        let cell: &'static AtomicU64 = Box::leak(Box::new(AtomicU64::new(0)));
        let at = cell as *const AtomicU64 as usize;
        // The writer starts first: the watch sets threads that already exist (and again every 3 s).
        let (go_tx, go_rx) = std::sync::mpsc::channel::<()>();
        let writer = std::thread::spawn(move || {
            go_rx.recv().unwrap();
            cell.store(42, Ordering::SeqCst);
        });
        let _one = ONE_AT_A_TIME.lock().unwrap_or_else(|e| e.into_inner());
        let before = PASSES.load(Ordering::Acquire);
        watch(&[(at, 8)], On::Write);
        // The pass that sets the registers runs on its own thread (a snapshot of the system's threads can take
        // a few hundred milliseconds).
        let began = std::time::Instant::now();
        while PASSES.load(Ordering::Acquire) == before && began.elapsed().as_secs() < 10 {
            std::thread::sleep(std::time::Duration::from_millis(20));
        }
        go_tx.send(()).unwrap();
        writer.join().unwrap();
        let (total, hits) = super::hits();
        stop();
        assert!(total >= 1, "no hit");
        assert!(!hits.is_empty());
    }

    #[inline(never)]
    extern "C" fn target(x: u64) -> u64 {
        std::hint::black_box(x.wrapping_mul(3))
    }

    #[test]
    fn an_instruction_run_is_caught_keyed_by_a_register_and_goes_on() {
        let _one = ONE_AT_A_TIME.lock().unwrap_or_else(|e| e.into_inner());
        let at = target as *const () as usize;
        let (go_tx, go_rx) = std::sync::mpsc::channel::<()>();
        let runner = std::thread::spawn(move || {
            go_rx.recv().unwrap();
            // rcx holds the argument at the function's first instruction (Windows x64).
            (0..3).map(|i| target(std::hint::black_box(0x5000 + i % 2))).sum::<u64>()
        });
        let before = PASSES.load(Ordering::Acquire);
        watch_exec(&[at], Some(1));
        let began = std::time::Instant::now();
        while PASSES.load(Ordering::Acquire) == before && began.elapsed().as_secs() < 10 {
            std::thread::sleep(std::time::Duration::from_millis(20));
        }
        go_tx.send(()).unwrap();
        let sum = runner.join().unwrap();
        let (total, hits) = super::hits();
        let keys: Vec<u64> = BOOK.lock().unwrap().hits.iter().flatten().map(|h| h.key).collect();
        stop();
        assert_eq!(sum, (0x5000 + 0x5001 + 0x5000) * 3);
        assert_eq!(total, 3);
        assert_eq!(hits.len(), 2);
        assert!(keys.contains(&0x5000) && keys.contains(&0x5001), "{keys:x?}");
    }

    #[test]
    fn a_hit_after_stop_is_cleared_not_left_to_end_the_process() {
        // As a watch that stops while a thread still has its registers: the handler sees ON false.
        let cell: &'static AtomicU64 = Box::leak(Box::new(AtomicU64::new(0)));
        let at = cell as *const AtomicU64 as usize;
        let (go_tx, go_rx) = std::sync::mpsc::channel::<()>();
        let writer = std::thread::spawn(move || {
            go_rx.recv().unwrap();
            cell.store(7, Ordering::SeqCst);
            cell.store(8, Ordering::SeqCst);
        });
        let _one = ONE_AT_A_TIME.lock().unwrap_or_else(|e| e.into_inner());
        let before = PASSES.load(Ordering::Acquire);
        watch(&[(at, 8)], On::Write);
        let began = std::time::Instant::now();
        while PASSES.load(Ordering::Acquire) == before && began.elapsed().as_secs() < 10 {
            std::thread::sleep(std::time::Duration::from_millis(20));
        }
        // Off without clearing the threads: the writer keeps DR0 armed.
        ON.store(false, Ordering::Release);
        GENERATION.fetch_add(1, Ordering::AcqRel);
        go_tx.send(()).unwrap();
        writer.join().unwrap();
        assert_eq!(cell.load(Ordering::SeqCst), 8);
    }
}
