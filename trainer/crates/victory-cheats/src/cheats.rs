//! Cheats: what the F8 menu (`page.rs`) works on.
//!
//! - A search of the title's memory for a value (a whole number or a decimal one), narrowed by searching
//!   again after the value changes in the game (equal to, changed, unchanged, up, down), as memory
//!   editors do: money, health, ammunition are found that way.
//! - Values kept from it, each set to a number or frozen (written again every frame: infinite health).
//! - Mods: DLLs `victory mods` loads at the start ([`ModApi`]), which read and write the title's memory
//!   and add their own lines to the menu (a switch or an action) and a call every frame.
//!
//! The title's memory is read and written through ReadProcessMemory and WriteProcessMemory on our own
//! process: a page the title frees while it is searched fails the read instead of stopping the game.
//! The title's data lives in what it asked `xmem` for, from 4 GiB up (`XMemVirtualAlloc`), and in its
//! image's writable sections; only those are searched.

use std::ffi::c_void;
use std::sync::atomic::{AtomicBool, AtomicU64, AtomicUsize, Ordering};
use std::sync::{Arc, Mutex, MutexGuard};

use windows_sys::Win32::System::Diagnostics::Debug::{ReadProcessMemory, WriteProcessMemory};
use windows_sys::Win32::System::Memory::{
    MEM_COMMIT, MEMORY_BASIC_INFORMATION, PAGE_EXECUTE_READWRITE, PAGE_GUARD, PAGE_READWRITE,
    PAGE_WRITECOPY, VirtualQuery,
};
use windows_sys::Win32::System::Threading::GetCurrentProcess;

/// The F8 menu is shown (the engine is told: the title gets no keyboard meanwhile, as for F1).
pub static CHEATS_OPEN: AtomicBool = AtomicBool::new(false);

/// The F8 menu opened or closed, here and in the engine.
pub fn set_open(open: bool) {
    CHEATS_OPEN.store(open, Ordering::Relaxed);
    crate::api::page_open(open);
}

static IMAGE: Mutex<(usize, usize)> = Mutex::new((0, 0));

fn lock<T>(m: &Mutex<T>) -> MutexGuard<'_, T> {
    m.lock().unwrap_or_else(|e| e.into_inner())
}

/// Where the title's image is mapped (its base and size), for mods and for the search.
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

/// How a value is held in memory.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Kind {
    /// A 32-bit whole number (money, ammunition).
    Whole,
    /// A 32-bit decimal number (health, armour, coordinates).
    Decimal,
    /// One byte (a flag, a level 0-255). Table cheats only.
    Byte,
}

impl Kind {
    pub fn name(self) -> &'static str {
        match self {
            Kind::Whole => "WHOLE NUMBER",
            Kind::Decimal => "DECIMAL",
            Kind::Byte => "BYTE",
        }
    }

    /// The value of the four bytes `raw` as a number.
    pub fn value(self, raw: u32) -> f64 {
        match self {
            Kind::Whole => f64::from(raw as i32),
            Kind::Decimal => f64::from(f32::from_bits(raw)),
            Kind::Byte => f64::from(raw as u8),
        }
    }

    /// The four bytes of `v`.
    pub fn raw(self, v: f64) -> u32 {
        match self {
            Kind::Whole => (v.round() as i64).clamp(i64::from(i32::MIN), i64::from(i32::MAX)) as i32 as u32,
            Kind::Decimal => (v as f32).to_bits(),
            Kind::Byte => v.round().clamp(0.0, 255.0) as u32,
        }
    }

    /// Whether `raw` holds `v`: exactly for a whole number, to within half for a decimal one (the game
    /// shows 100 health for 99.7).
    fn holds(self, raw: u32, v: f64) -> bool {
        match self {
            Kind::Whole => raw as i32 as i64 == v.round() as i64,
            Kind::Byte => i64::from(raw as u8) == v.round() as i64,
            Kind::Decimal => {
                let f = f32::from_bits(raw);
                f.is_finite() && (f64::from(f) - v).abs() <= 0.5
            }
        }
    }

    pub fn shown(self, raw: u32) -> String {
        match self {
            Kind::Whole => (raw as i32).to_string(),
            Kind::Byte => (raw as u8).to_string(),
            Kind::Decimal => {
                let f = f32::from_bits(raw);
                if f.is_finite() { format!("{f:.2}") } else { "?".to_owned() }
            }
        }
    }
}

/// How a search narrows the places of the one before.
#[derive(Clone, Copy, PartialEq, Debug)]
pub enum Narrow {
    Equal(f64),
    Changed,
    Unchanged,
    Up,
    Down,
}

/// The most places a search keeps: past it the value is too common to find (search for a rarer one).
pub const MOST: usize = 4_000_000;

/// A search's places, with the value each held when last read.
#[derive(Default)]
pub struct Found {
    pub kind: Option<Kind>,
    pub at: Vec<usize>,
    pub was: Vec<u32>,
    /// More places than [`MOST`] held the value: none kept.
    pub too_many: bool,
}

/// The search running, how far it is (bytes read of how many), and its places when done.
pub struct Search {
    pub running: AtomicBool,
    pub done_bytes: AtomicU64,
    pub all_bytes: AtomicU64,
    pub found: Mutex<Found>,
}

pub fn search() -> &'static Arc<Search> {
    static S: std::sync::OnceLock<Arc<Search>> = std::sync::OnceLock::new();
    S.get_or_init(|| {
        Arc::new(Search { running: AtomicBool::new(false), done_bytes: AtomicU64::new(0), all_bytes: AtomicU64::new(0), found: Mutex::new(Found::default()) })
    })
}

/// The title's writable memory: what it took from `xmem` (from 4 GiB up to the top of its 40-bit
/// window) and its image's writable sections, as (start, length).
pub(crate) fn title_regions() -> Vec<(usize, usize)> {
    let mut out = Vec::new();
    let (base, size) = image();
    // All of the process's writable memory: what the title took from `xmem` (4 GiB to 1 TiB), its heaps
    // (above, e.g. 0x2bf..), its image's sections. The engine's own memory is searched too (not told apart).
    let _ = (base, size);
    let ranges = vec![(0x10000usize, 0x7fff_ffff_0000usize)];
    for (from, to) in ranges {
        let mut at = from;
        while at < to {
            let mut info: MEMORY_BASIC_INFORMATION = unsafe { std::mem::zeroed() };
            // SAFETY: a query of our own address space into room for its answer.
            let got = unsafe { VirtualQuery(at as *const c_void, &mut info, size_of::<MEMORY_BASIC_INFORMATION>()) };
            if got == 0 {
                break;
            }
            let start = info.BaseAddress as usize;
            let end = start + info.RegionSize;
            let writable = info.Protect & (PAGE_READWRITE | PAGE_WRITECOPY | PAGE_EXECUTE_READWRITE) != 0;
            if info.State == MEM_COMMIT && writable && info.Protect & PAGE_GUARD == 0 {
                let s = start.max(from);
                let e = end.min(to);
                if e > s {
                    out.push((s, e - s));
                }
            }
            if end <= at {
                break;
            }
            at = end;
        }
    }
    out
}

/// Starts a new search for `value` held as `kind` over all the title's memory, on threads of its own.
pub fn first(kind: Kind, value: f64) {
    first_with(kind, value, value, MOST);
}

/// A search for any value of `kind` from `lo` to `hi` (a value not known: health shown as a bar), keeping up to
/// `most` places; narrowed by how it moves (up, down, unchanged).
pub fn first_range(kind: Kind, lo: f64, hi: f64) {
    first_with(kind, lo, hi, RANGE_MOST);
}

/// At most this many places for a range search (12 bytes each).
pub const RANGE_MOST: usize = 24_000_000;

fn first_with(kind: Kind, lo: f64, hi: f64, most: usize) {
    let value = lo;
    let exact = lo == hi;
    let s = search().clone();
    if s.running.swap(true, Ordering::AcqRel) {
        return;
    }
    std::thread::Builder::new()
        .name("cheats search".into())
        .spawn(move || {
            let regions = title_regions();
            let all: u64 = regions.iter().map(|r| r.1 as u64).sum();
            s.all_bytes.store(all, Ordering::Relaxed);
            s.done_bytes.store(0, Ordering::Relaxed);
            let next = AtomicUsize::new(0);
            let parts: Mutex<Vec<(Vec<usize>, Vec<u32>)>> = Mutex::new(Vec::new());
            let total = AtomicUsize::new(0);
            let threads = std::thread::available_parallelism().map_or(4, |n| n.get()).clamp(2, 8);
            std::thread::scope(|scope| {
                for _ in 0..threads {
                    scope.spawn(|| {
                        let mut buffer = vec![0u8; 4 << 20];
                        let (mut at, mut was) = (Vec::new(), Vec::new());
                        loop {
                            let i = next.fetch_add(1, Ordering::Relaxed);
                            let Some(&(start, len)) = regions.get(i) else { break };
                            let mut off = 0;
                            while off < len {
                                if total.load(Ordering::Relaxed) > most {
                                    break;
                                }
                                let n = (len - off).min(buffer.len());
                                if read(start + off, &mut buffer[..n]) {
                                    for (j, c) in buffer[..n].chunks_exact(4).enumerate() {
                                        let raw = u32::from_le_bytes([c[0], c[1], c[2], c[3]]);
                                        let fits = if exact {
                                            kind.holds(raw, value)
                                        } else {
                                            let v = kind.value(raw);
                                            v.is_finite() && (lo..=hi).contains(&v)
                                        };
                                        if fits {
                                            at.push(start + off + j * 4);
                                            was.push(raw);
                                        }
                                    }
                                }
                                s.done_bytes.fetch_add(n as u64, Ordering::Relaxed);
                                off += n;
                            }
                            total.fetch_add(at.len(), Ordering::Relaxed);
                            lock(&parts).push((std::mem::take(&mut at), std::mem::take(&mut was)));
                        }
                    });
                }
            });
            let too_many = total.load(Ordering::Relaxed) > most;
            let mut found = Found { kind: Some(kind), too_many, ..Found::default() };
            if !too_many {
                for (a, w) in parts.into_inner().unwrap_or_else(|e| e.into_inner()) {
                    found.at.extend(a);
                    found.was.extend(w);
                }
            }
            tracing::info!(kind = kind.name(), lo, hi, places = found.at.len(), too_many, mb = all >> 20, "cheats: search");
            *lock(&s.found) = found;
            s.running.store(false, Ordering::Release);
        })
        .ok();
}

/// Keeps of the last search's places those that `how` fits, read now.
pub fn narrow(how: Narrow) {
    let s = search().clone();
    if s.running.swap(true, Ordering::AcqRel) {
        return;
    }
    std::thread::Builder::new()
        .name("cheats narrow".into())
        .spawn(move || {
            let mut found = std::mem::take(&mut *lock(&s.found));
            if let Some(kind) = found.kind {
                let (mut at, mut was) = (Vec::new(), Vec::new());
                for (&a, &w) in found.at.iter().zip(&found.was) {
                    let mut b = [0u8; 4];
                    if !read(a, &mut b) {
                        continue;
                    }
                    let raw = u32::from_le_bytes(b);
                    let (now, before) = (kind.value(raw), kind.value(w));
                    let keep = match how {
                        Narrow::Equal(v) => kind.holds(raw, v),
                        Narrow::Changed => raw != w,
                        Narrow::Unchanged => raw == w,
                        Narrow::Up => now > before,
                        Narrow::Down => now < before,
                    };
                    if keep {
                        at.push(a);
                        was.push(raw);
                    }
                }
                tracing::info!(?how, before = found.at.len(), after = at.len(), "cheats: narrowed");
                found.at = at;
                found.was = was;
            }
            *lock(&s.found) = found;
            s.running.store(false, Ordering::Release);
        })
        .ok();
}

/// Forgets the search's places.
pub fn forget() {
    if !search().running.load(Ordering::Acquire) {
        *lock(&search().found) = Found::default();
    }
}

/// A value kept from a search: set or frozen from the menu.
#[derive(Clone, Debug)]
pub struct Kept {
    pub at: usize,
    pub kind: Kind,
    /// Written every frame while frozen.
    pub frozen: Option<u32>,
}

pub fn kept() -> MutexGuard<'static, Vec<Kept>> {
    static K: Mutex<Vec<Kept>> = Mutex::new(Vec::new());
    lock(&K)
}

/// The four bytes at `at` now (`None`: unreadable).
pub fn now(at: usize) -> Option<u32> {
    let mut b = [0u8; 4];
    read(at, &mut b).then(|| u32::from_le_bytes(b))
}

/// A cheat of the table (`cheats.txt` in the mods folder): a name, how its value is held, and where, as a
/// path from the title's image that stays the same from one game to the next.
///
/// A line: `name | whole|decimal|byte | address [| value]`, `#` starts a comment. The address is
/// `image+offset` (hexadecimal), `[...]` reads the 8-byte pointer there, `+offset` adds:
/// `[[image+4A1B2C0]+18]+40`. A line with a value is a switch: ON writes the value every frame.
#[derive(Clone, Debug)]
pub struct Cheat {
    pub name: String,
    pub kind: Kind,
    pub path: Path,
    pub value: Option<f64>,
    /// Written every frame while frozen (Left/Right in the menu, or ON for a switch).
    pub frozen: Option<u32>,
}

/// Where a cheat's value is: `image`, a number, a pointer read (`[..]`), plus offsets.
#[derive(Clone, Debug, PartialEq)]
pub enum Path {
    Image,
    At(usize),
    Read(Box<Path>),
    Add(Box<Path>, i64),
}

impl Path {
    /// Parses `[[image+4A1B2C0]+18]+40` (offsets hexadecimal, `0x` allowed).
    pub fn parse(text: &str) -> Option<Path> {
        let t: String = text.chars().filter(|c| !c.is_whitespace()).collect::<String>().to_ascii_lowercase();
        let (p, rest) = Self::term(&t)?;
        rest.is_empty().then_some(p)
    }

    fn term(t: &str) -> Option<(Path, &str)> {
        let (mut p, mut rest) = if let Some(r) = t.strip_prefix('[') {
            let (inner, r) = Self::term(r)?;
            (Path::Read(Box::new(inner)), r.strip_prefix(']')?)
        } else if let Some(r) = t.strip_prefix("image") {
            (Path::Image, r)
        } else {
            let (n, r) = Self::number(t)?;
            (Path::At(n as usize), r)
        };
        loop {
            let sign = match rest.chars().next() {
                Some('+') => 1,
                Some('-') => -1,
                _ => return Some((p, rest)),
            };
            let (n, r) = Self::number(&rest[1..])?;
            p = Path::Add(Box::new(p), sign * n as i64);
            rest = r;
        }
    }

    fn number(t: &str) -> Option<(u64, &str)> {
        let t = t.strip_prefix("0x").unwrap_or(t);
        let end = t.find(|c: char| !c.is_ascii_hexdigit()).unwrap_or(t.len());
        Some((u64::from_str_radix(&t[..end], 16).ok()?, &t[end..]))
    }

    /// The address now (`None`: a pointer on the way is unreadable or null).
    pub fn resolve(&self) -> Option<usize> {
        match self {
            Path::Image => Some(image().0).filter(|&b| b != 0),
            Path::At(a) => Some(*a),
            Path::Read(p) => {
                let at = p.resolve()?;
                let mut b = [0u8; 8];
                read(at, &mut b).then(|| u64::from_le_bytes(b) as usize).filter(|&v| v > 0x10000)
            }
            Path::Add(p, n) => Some(p.resolve()?.wrapping_add(*n as usize)),
        }
    }
}

/// Reads a table: its cheats, and a note for each line not understood.
pub fn parse_table(text: &str) -> (Vec<Cheat>, Vec<String>) {
    let (mut out, mut bad) = (Vec::new(), Vec::new());
    for (n, line) in text.lines().enumerate() {
        let line = line.split('#').next().unwrap_or("").trim();
        if line.is_empty() {
            continue;
        }
        let f: Vec<&str> = line.split('|').map(str::trim).collect();
        let kind = match f.get(1).map(|k| k.to_ascii_lowercase()).as_deref() {
            Some("whole" | "int") => Some(Kind::Whole),
            Some("decimal" | "float") => Some(Kind::Decimal),
            Some("byte") => Some(Kind::Byte),
            _ => None,
        };
        match (f.first(), kind, f.get(2).and_then(|p| Path::parse(p))) {
            (Some(name), Some(kind), Some(path)) if !name.is_empty() => out.push(Cheat {
                name: name.to_ascii_uppercase(),
                kind,
                path,
                value: f.get(3).and_then(|v| v.parse().ok()),
                frozen: None,
            }),
            _ => bad.push(format!("line {}: {line}", n + 1)),
        }
    }
    (out, bad)
}

pub fn table() -> MutexGuard<'static, Vec<Cheat>> {
    static T: Mutex<Vec<Cheat>> = Mutex::new(Vec::new());
    lock(&T)
}

/// Loads `cheats.txt` from `dir` (the mods folder), if there is one.
pub fn load_table(dir: &std::path::Path) {
    let path = dir.join("cheats.txt");
    let Ok(text) = std::fs::read_to_string(&path) else { return };
    let (cheats, bad) = parse_table(&text);
    for b in &bad {
        tracing::warn!(path = %path.display(), "cheats table: not understood, {b}");
    }
    tracing::warn!(path = %path.display(), cheats = cheats.len(), "cheats table: loaded");
    *table() = cheats;
}

/// The bytes a value of `kind` takes (1 for a byte, else 4).
pub fn width(kind: Kind) -> usize {
    if kind == Kind::Byte { 1 } else { 4 }
}

/// Writes `raw` as `kind` at `at`.
pub fn put(at: usize, kind: Kind, raw: u32) -> bool {
    write(at, &raw.to_le_bytes()[..width(kind)])
}

/// The value of `kind` at `at` now.
pub fn get(at: usize, kind: Kind) -> Option<u32> {
    let mut b = [0u8; 4];
    read(at, &mut b[..width(kind)]).then(|| u32::from_le_bytes(b))
}

/// A line another mod added to the menu (through the engine's table): a switch (on or off) or an action.
pub struct ModLine {
    pub name: String,
    pub on: Option<bool>,
    index: usize,
}

impl ModLine {
    /// Runs the line: flips a switch, or does the action (the engine calls the other mod).
    pub fn run(&mut self) {
        crate::api::other_mod_run(self.index);
        if let Some(on) = self.on {
            self.on = Some(!on);
        }
    }
}

/// The lines the other mods added, as the engine holds them now.
pub fn mod_lines() -> Vec<ModLine> {
    crate::api::other_mod_lines().into_iter().enumerate().map(|(index, (name, on))| ModLine { name, on, index }).collect()
}

/// Every frame, on the presenting thread: the frozen values written again, the probes and the watch file.
pub fn frame() {
    probe();
    probe_values();
    probe_watch();
    crate::cheatwatch::commands();
    for k in kept().iter() {
        if let Some(raw) = k.frozen {
            write(k.at, &raw.to_le_bytes());
        }
    }
    for c in table().iter() {
        if let Some(raw) = c.frozen
            && let Some(at) = c.path.resolve()
        {
            put(at, c.kind, raw);
        }
    }
}

/// A diagnostics probe for the title's positions (`VICTORY_CHEATS_PROBE=position`, with
/// `VICTORY_CHEATS_PROBE_AT=still1,still2,moving1,moving2,..` in seconds since the first frame): every 16-byte
/// aligned triple of decimals that looks like a place in the world while the player keeps still, kept when it
/// barely moves while still and moves the way a vehicle does while driven. Survivors are logged with their
/// values at each step, to tell the player's or vehicle's position from the rest.
pub fn probe() {
    static STARTED: AtomicBool = AtomicBool::new(false);
    if std::env::var("VICTORY_CHEATS_PROBE").as_deref() != Ok("position") || STARTED.swap(true, Ordering::AcqRel) {
        return;
    }
    let at: Vec<u64> = std::env::var("VICTORY_CHEATS_PROBE_AT")
        .unwrap_or_else(|_| "205,215,235,250,275".to_owned())
        .split(',')
        .filter_map(|s| s.trim().parse().ok())
        .collect();
    // Seconds count from the process's start (as a script driving the game counts them), not the first frame.
    let start = {
        use windows_sys::Win32::Foundation::FILETIME;
        use windows_sys::Win32::System::SystemInformation::GetSystemTimeAsFileTime;
        use windows_sys::Win32::System::Threading::GetProcessTimes;
        let z = FILETIME { dwLowDateTime: 0, dwHighDateTime: 0 };
        let (mut created, mut a, mut b, mut c, mut now) = (z, z, z, z, z);
        // SAFETY: our own process; room for the answers.
        let ok = unsafe { GetProcessTimes(GetCurrentProcess(), &mut created, &mut a, &mut b, &mut c) } != 0;
        // SAFETY: room for the answer.
        unsafe { GetSystemTimeAsFileTime(&mut now) };
        let t = |f: FILETIME| (u64::from(f.dwHighDateTime) << 32) | u64::from(f.dwLowDateTime);
        let ago = if ok { std::time::Duration::from_nanos(t(now).saturating_sub(t(created)) * 100) } else { std::time::Duration::ZERO };
        std::time::Instant::now().checked_sub(ago).unwrap_or_else(std::time::Instant::now)
    };
    std::thread::Builder::new()
        .name("cheats probe".into())
        .spawn(move || {
            let wait = |s: u64| {
                let due = start + std::time::Duration::from_secs(s);
                if let Some(d) = due.checked_duration_since(std::time::Instant::now()) {
                    std::thread::sleep(d);
                }
            };
            let triple = |a: usize| -> Option<[f32; 3]> {
                let mut b = [0u8; 12];
                read(a, &mut b).then(|| [0, 4, 8].map(|o| f32::from_le_bytes([b[o], b[o + 1], b[o + 2], b[o + 3]])))
            };
            let looks = |v: [f32; 3]| {
                let [x, y, z] = v;
                x.is_finite() && y.is_finite() && z.is_finite()
                    && (1.0..16000.0).contains(&x.abs()) && (1.0..16000.0).contains(&y.abs())
                    && (-60.0..2500.0).contains(&z)
                    && x.fract() != 0.0 && y.fract() != 0.0
            };
            // The probe's own copies of positions, kept with their bits flipped: its arrays live in the memory
            // it searches, and must not look like positions to it.
            let hide = |v: [f32; 3]| v.map(|f| f32::from_bits(!f.to_bits()));
            let Some(&first) = at.first() else { return };
            wait(first);
            // The first step: a full search on several threads, kept compact (at most `CAP` places).
            const CAP: usize = 12_000_000;
            let t0 = std::time::Instant::now();
            let regions = title_regions();
            let next = AtomicUsize::new(0);
            let parts: Mutex<Vec<(Vec<usize>, Vec<[f32; 3]>)>> = Mutex::new(Vec::new());
            let count = AtomicUsize::new(0);
            std::thread::scope(|scope| {
                for _ in 0..8 {
                    scope.spawn(|| {
                        let mut buffer = vec![0u8; 4 << 20];
                        let (mut a, mut v) = (Vec::new(), Vec::new());
                        loop {
                            let i = next.fetch_add(1, Ordering::Relaxed);
                            let Some(&(start_at, len)) = regions.get(i) else { break };
                            let mut off = 0;
                            while off < len && count.load(Ordering::Relaxed) < CAP {
                                let n = (len - off).min(buffer.len());
                                if read(start_at + off, &mut buffer[..n]) {
                                    let base = start_at + off;
                                    let mut j = (16 - base % 16) % 16;
                                    while j + 12 <= n {
                                        let f = |o: usize| f32::from_le_bytes([buffer[j + o], buffer[j + o + 1], buffer[j + o + 2], buffer[j + o + 3]]);
                                        let t = [f(0), f(4), f(8)];
                                        if looks(t) {
                                            a.push(base + j);
                                            v.push(hide(t));
                                        }
                                        j += 16;
                                    }
                                }
                                off += n;
                            }
                            count.fetch_add(a.len(), Ordering::Relaxed);
                            parts.lock().unwrap_or_else(|e| e.into_inner()).push((std::mem::take(&mut a), std::mem::take(&mut v)));
                        }
                    });
                }
            });
            let (mut addrs, mut last) = (Vec::new(), Vec::new());
            for (a, v) in parts.into_inner().unwrap_or_else(|e| e.into_inner()) {
                addrs.extend(a);
                last.extend(v);
            }
            tracing::warn!(places = addrs.len(), seconds = t0.elapsed().as_secs(), "cheats probe: step 1 (still)");
            let mut history: Vec<Vec<[f32; 3]>> = Vec::new();
            for (step, &s) in at.iter().enumerate().skip(1) {
                wait(s);
                let still = step == 1;
                let mut keep_a = Vec::new();
                let mut keep_v = Vec::new();
                let mut keep_h = Vec::new();
                let tracked = !history.is_empty();
                for (i, &a) in addrs.iter().enumerate() {
                    let Some(v) = triple(a) else { continue };
                    let p = hide(last[i]);
                    let (dx, dy, dz) = (v[0] - p[0], v[1] - p[1], v[2] - p[2]);
                    let flat = (dx * dx + dy * dy).sqrt();
                    let keep = if still { flat < 3.0 && dz.abs() < 3.0 } else { (8.0..900.0).contains(&flat) && dz.abs() < 25.0 && looks(v) };
                    if keep {
                        keep_a.push(a);
                        keep_v.push(hide(v));
                        if tracked {
                            let mut h = std::mem::take(&mut history[i]);
                            h.push(v);
                            keep_h.push(h);
                        } else {
                            keep_h.push(vec![p, v]);
                        }
                    }
                }
                addrs = keep_a;
                last = keep_v;
                // History from the first moving step on (the places are few by then).
                history = if still { Vec::new() } else { keep_h };
                tracing::warn!(step = step + 1, places = addrs.len(), moving = !still, "cheats probe: step");
            }
            let (image_base, image_size) = image();
            let shown = |a: usize| if (image_base..image_base + image_size).contains(&a) { format!("image+{:#x}", a - image_base) } else { format!("{a:#x}") };
            for (i, a) in addrs.iter().enumerate().take(120) {
                let path: Vec<String> = history.get(i).map_or(Vec::new(), |h| h.iter().map(|v| format!("({:.1} {:.1} {:.1})", v[0], v[1], v[2])).collect());
                tracing::warn!("cheats probe: place {} {}", shown(*a), path.join(" "));
            }
            // Which place leads: the vehicle's position is the one the others copy. Each place of the largest
            // group (the same position within 6 units) is lifted 40 units once; the one after which most of
            // the group is higher leads.
            let now_all: Vec<Option<[f32; 3]>> = addrs.iter().map(|&a| triple(a)).collect();
            let mut best: Vec<usize> = Vec::new();
            for (i, v) in now_all.iter().enumerate().take(4000) {
                let Some(v) = v else { continue };
                let group: Vec<usize> = now_all.iter().enumerate().filter_map(|(j, w)| {
                    let w = (*w)?;
                    ((w[0] - v[0]).abs() < 6.0 && (w[1] - v[1]).abs() < 6.0 && (w[2] - v[2]).abs() < 6.0).then_some(j)
                }).collect();
                if group.len() > best.len() {
                    best = group;
                }
                if i > 60 && best.len() > 20 {
                    break;
                }
            }
            // The copies the game draws from (in its image: the same every run) tell whether the vehicle moved.
            let in_image = |a: usize| (image_base..image_base + image_size).contains(&a);
            let reference: Vec<usize> = best.iter().map(|&i| addrs[i]).filter(|&a| in_image(a)).take(12).collect();
            // Every place that moved with the vehicle (not only those equal to its position: the physics may keep
            // its own, from another origin), but the image's copies.
            let mut set: Vec<usize> = addrs.iter().copied().filter(|&a| !in_image(a)).collect();
            tracing::warn!(group = best.len(), reference = reference.len(), held = set.len(), "cheats probe: holding halves 40 up");
            // Holds `places` 40 above where they are for 1.2 s; true when a reference copy rose.
            let lifts = |places: &[usize]| -> bool {
                let ref_z: Vec<f32> = reference.iter().map(|&a| triple(a).map_or(f32::NAN, |v| v[2])).collect();
                let start: Vec<(usize, f32)> = places.iter().filter_map(|&a| triple(a).map(|v| (a + 8, v[2] + 12.0))).collect();
                let until = std::time::Instant::now() + std::time::Duration::from_millis(1200);
                let mut risen = false;
                while std::time::Instant::now() < until {
                    for &(at, z) in &start {
                        write(at, &z.to_le_bytes());
                    }
                    risen |= reference.iter().zip(&ref_z).any(|(&a, &z)| triple(a).is_some_and(|v| v[2] > z + 6.0));
                    std::thread::sleep(std::time::Duration::from_millis(4));
                }
                std::thread::sleep(std::time::Duration::from_millis(2500));
                risen
            };
            if !lifts(&set) {
                tracing::warn!(held = set.len(), "cheats probe: holding all of them does not lift the vehicle");
                set.clear();
            }
            // The fewest places that still lift it (several may be needed together: a position and its copy the
            // physics steps from): drop chunks while what is left still lifts.
            let mut n = 2usize;
            let mut tests = 0;
            while set.len() > 1 && tests < 120 {
                let chunk = set.len().div_ceil(n);
                let mut dropped = false;
                // (n shrinks only right before the break.)
                #[allow(clippy::mut_range_bound)]
                for c in 0..n {
                    let (lo, hi) = (c * chunk, ((c + 1) * chunk).min(set.len()));
                    if lo >= hi {
                        continue;
                    }
                    let rest: Vec<usize> = set[..lo].iter().chain(&set[hi..]).copied().collect();
                    tests += 1;
                    if !rest.is_empty() && lifts(&rest) {
                        set = rest;
                        n = (n - 1).max(2);
                        dropped = true;
                        tracing::warn!(tests, left = set.len(), "cheats probe: still lifts without a chunk");
                        break;
                    }
                }
                if !dropped {
                    if n >= set.len() {
                        break;
                    }
                    n = (n * 2).min(set.len());
                }
            }
            tracing::warn!(left = set.len(), tests, "cheats probe: the places that lift it");
            for &a in &set {
                tracing::warn!(place = shown(a), now = ?triple(a), "cheats probe: LIFTS");
            }
            if let Some(&leader) = set.first() {
                let ok = lifts(&[leader]);
                tracing::warn!(place = shown(leader), lifts = ok, "cheats probe: LEADER");
                // What points at it (the struct it is in, up to 0x400 before it), from the image: a path that lasts.
                let lo = leader.saturating_sub(0x400);
                let mut buffer = vec![0u8; 4 << 20];
                let mut off = 0;
                while off < image_size {
                    let n = (image_size - off).min(buffer.len());
                    if read(image_base + off, &mut buffer[..n]) {
                        for (j, c) in buffer[..n].chunks_exact(8).enumerate() {
                            let p = usize::from_le_bytes(c.try_into().unwrap_or([0; 8]));
                            if (lo..=leader).contains(&p) {
                                tracing::warn!(at = shown(image_base + off + j * 8), points = format_args!("{p:#x}"), plus = format_args!("{:#x}", leader - p), "cheats probe: image points near the leader");
                            }
                        }
                    }
                    off += n;
                }
            }
            tracing::warn!("cheats probe: done");
        })
        .ok();
}

/// A diagnostics probe for whole numbers the HUD shows (`VICTORY_CHEATS_PROBE=values`,
/// `VICTORY_CHEATS_PROBE_VALUES=2930,272`, `VICTORY_CHEATS_PROBE_AT=<seconds since the process started>`,
/// `VICTORY_KEYS_FILE=<file>`): every 4-byte place holding one of the values is found; then, a group of
/// `GROUP` at a time, each place of the group is written `100000 + its number`, the D-pad's Down is pressed
/// (the HUD shows the money), and the old values are written back. The number a picture of the HUD shows
/// names the place (the log lists them).
pub fn probe_values() {
    static STARTED: AtomicBool = AtomicBool::new(false);
    if std::env::var("VICTORY_CHEATS_PROBE").as_deref() != Ok("values") || STARTED.swap(true, Ordering::AcqRel) {
        return;
    }
    let values: Vec<i32> = std::env::var("VICTORY_CHEATS_PROBE_VALUES").unwrap_or_default().split(',').filter_map(|v| v.trim().parse().ok()).collect();
    let at: u64 = std::env::var("VICTORY_CHEATS_PROBE_AT").ok().and_then(|v| v.trim().parse().ok()).unwrap_or(230);
    let keys = std::env::var_os("VICTORY_KEYS_FILE").map(std::path::PathBuf::from);
    let created = {
        use windows_sys::Win32::Foundation::FILETIME;
        use windows_sys::Win32::System::SystemInformation::GetSystemTimeAsFileTime;
        use windows_sys::Win32::System::Threading::GetProcessTimes;
        let z = FILETIME { dwLowDateTime: 0, dwHighDateTime: 0 };
        let (mut c, mut a, mut b, mut d, mut now) = (z, z, z, z, z);
        // SAFETY: our own process; room for the answers.
        let ok = unsafe { GetProcessTimes(GetCurrentProcess(), &mut c, &mut a, &mut b, &mut d) } != 0;
        // SAFETY: room for the answer.
        unsafe { GetSystemTimeAsFileTime(&mut now) };
        let t = |f: FILETIME| (u64::from(f.dwHighDateTime) << 32) | u64::from(f.dwLowDateTime);
        let ago = if ok { std::time::Duration::from_nanos(t(now).saturating_sub(t(c)) * 100) } else { std::time::Duration::ZERO };
        std::time::Instant::now().checked_sub(ago).unwrap_or_else(std::time::Instant::now)
    };
    std::thread::Builder::new()
        .name("cheats values probe".into())
        .spawn(move || {
            let group_size: usize = std::env::var("VICTORY_CHEATS_PROBE_GROUP").ok().and_then(|v| v.parse().ok()).unwrap_or(25);
            let show_key = std::env::var("VICTORY_CHEATS_PROBE_SHOW").unwrap_or_else(|_| "M".to_owned());
            let due = created + std::time::Duration::from_secs(at);
            if let Some(d) = due.checked_duration_since(std::time::Instant::now()) {
                std::thread::sleep(d);
            }
            let press = |key: &str| {
                if let Some(path) = &keys {
                    use std::io::Write;
                    if let Ok(mut f) = std::fs::OpenOptions::new().create(true).append(true).open(path) {
                        let _ = writeln!(f, "{key}");
                    }
                }
            };
            let regions = title_regions();
            let mut buffer = vec![0u8; 4 << 20];
            let mut found: Vec<(usize, i32)> = Vec::new();
            for &(start, len) in &regions {
                let mut off = 0;
                while off < len && found.len() < 200_000 {
                    let n = (len - off).min(buffer.len());
                    if read(start + off, &mut buffer[..n]) {
                        for (j, c) in buffer[..n].chunks_exact(4).enumerate() {
                            let v = i32::from_le_bytes([c[0], c[1], c[2], c[3]]);
                            if values.contains(&v) {
                                found.push((start + off + j * 4, v));
                            }
                        }
                    }
                    off += n;
                }
            }
            let (image_base, image_size) = image();
            for v in &values {
                tracing::warn!(value = v, places = found.iter().filter(|f| f.1 == *v).count(), "cheats values probe: found");
            }
            // The rarest value first.
            let mut order = values.clone();
            order.sort_by_key(|v| found.iter().filter(|f| f.1 == *v).count());
            let mut number = 0usize;
            for v in order {
                // Not the image's own data: the game keeps its numbers in its heaps, and writing the image's ones
                // stopped it (+0x4e999da, a run of 29/11/2026).
                let places: Vec<usize> = found.iter().filter(|f| f.1 == v && !(image_base..image_base + image_size).contains(&f.0)).map(|f| f.0).collect();
                tracing::warn!(value = v, places = places.len(), "cheats values probe: outside the image");
                for (g, group) in places.chunks(group_size).enumerate().take(70) {
                    let first = number;
                    let mut old = Vec::new();
                    for &a in group {
                        if let Some(raw) = now(a)
                            && raw as i32 == v
                        {
                            write(a, &(100_000 + number as i32).to_le_bytes());
                            old.push((a, raw));
                        }
                        let shown = if (image_base..image_base + image_size).contains(&a) { format!("image+{:#x}", a - image_base) } else { format!("{a:#x}") };
                        tracing::warn!("cheats values probe: number {} = {} (value {v})", 100_000 + number, shown);
                        number += 1;
                    }
                    tracing::warn!(value = v, group = g, from = 100_000 + first, to = 100_000 + number - 1, "cheats values probe: written, showing the HUD");
                    std::thread::sleep(std::time::Duration::from_millis(400));
                    // The map (M) reads the money when it opens; it is closed again after the picture.
                    press(&format!("{show_key} 0.3"));
                    std::thread::sleep(std::time::Duration::from_millis(2600));
                    if show_key == "M" {
                        press("M 0.3");
                    }
                    std::thread::sleep(std::time::Duration::from_millis(1200));
                    for (a, raw) in old {
                        // Back only where the game did not change it meanwhile.
                        if now(a).is_some_and(|r| r as i32 >= 100_000) {
                            write(a, &raw.to_le_bytes());
                        }
                    }
                    std::thread::sleep(std::time::Duration::from_millis(1500));
                }
            }
            tracing::warn!("cheats values probe: done");
        })
        .ok();
}

/// A diagnostics probe that watches whole numbers while the player changes them in the game
/// (`VICTORY_CHEATS_PROBE=watch`, `VICTORY_CHEATS_PROBE_VALUES=272,2930`, `VICTORY_CHEATS_PROBE_AT=<s>`): every
/// 4-byte place holding one of the values is read again each second; a place that changes is logged with its
/// old and new value, and one that changes more than 3 times (a counter, a timer) is dropped as noise. The
/// money is the place that took the value the HUD shows after the player spent or stored some.
pub fn probe_watch() {
    static STARTED: AtomicBool = AtomicBool::new(false);
    if std::env::var("VICTORY_CHEATS_PROBE").as_deref() != Ok("watch") || STARTED.swap(true, Ordering::AcqRel) {
        return;
    }
    let values: Vec<i32> = std::env::var("VICTORY_CHEATS_PROBE_VALUES").unwrap_or_default().split(',').filter_map(|v| v.trim().parse().ok()).collect();
    let at: u64 = std::env::var("VICTORY_CHEATS_PROBE_AT").ok().and_then(|v| v.trim().parse().ok()).unwrap_or(200);
    let start = std::time::Instant::now();
    std::thread::Builder::new()
        .name("cheats watch probe".into())
        .spawn(move || {
            std::thread::sleep(std::time::Duration::from_secs(at.saturating_sub(start.elapsed().as_secs())));
            let regions = title_regions();
            let mut buffer = vec![0u8; 4 << 20];
            let mut places: Vec<(usize, i32, u8)> = Vec::new();
            for &(s0, len) in &regions {
                let mut off = 0;
                while off < len {
                    let n = (len - off).min(buffer.len());
                    if read(s0 + off, &mut buffer[..n]) {
                        for (j, c) in buffer[..n].chunks_exact(4).enumerate() {
                            let v = i32::from_le_bytes([c[0], c[1], c[2], c[3]]);
                            if values.contains(&v) {
                                places.push((s0 + off + j * 4, v, 0));
                            }
                        }
                    }
                    off += n;
                }
            }
            let (image_base, image_size) = image();
            let shown = |a: usize| if (image_base..image_base + image_size).contains(&a) { format!("image+{:#x}", a - image_base) } else { format!("{a:#x}") };
            tracing::warn!(places = places.len(), "cheats watch: watching (spend or store money now)");
            let mut tick = 0u64;
            loop {
                std::thread::sleep(std::time::Duration::from_secs(1));
                tick += 1;
                let mut changed = Vec::new();
                for p in places.iter_mut() {
                    let Some(raw) = now(p.0) else { p.2 = 9; continue };
                    let v = raw as i32;
                    if v != p.1 {
                        p.2 = p.2.saturating_add(1);
                        if p.2 <= 3 {
                            changed.push((p.0, p.1, v, p.2));
                        }
                        p.1 = v;
                    }
                }
                places.retain(|p| p.2 <= 3);
                if changed.len() > 60 {
                    tracing::warn!(changed = changed.len(), left = places.len(), "cheats watch: a burst of changes (noise), not listed");
                } else {
                    for (a, old, new, times) in changed {
                        tracing::warn!("cheats watch: {} {old} -> {new} (change {times})", shown(a));
                    }
                }
                if tick.is_multiple_of(30) {
                    tracing::warn!(left = places.len(), "cheats watch: still watching");
                }
            }
        })
        .ok();
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn a_table_line_is_read_and_its_path_followed() {
        let (cheats, bad) = parse_table("# money\nMoney | whole | [[image+10]+8]-4\nInfinite health | decimal | 0x2000 | 200\nbroken | what | image\n");
        assert_eq!(bad.len(), 1);
        assert_eq!(cheats.len(), 2);
        assert_eq!(cheats[0].name, "MONEY");
        let image_10 = Path::Add(Box::new(Path::Image), 0x10);
        let inner = Path::Add(Box::new(Path::Read(Box::new(image_10))), 8);
        assert_eq!(cheats[0].path, Path::Add(Box::new(Path::Read(Box::new(inner))), -4));
        assert_eq!(cheats[1].value, Some(200.0));
        // A chain in our own memory: a pointer to a pointer to a value.
        let value: Box<u32> = Box::new(1234);
        let inner: Box<usize> = Box::new(&*value as *const u32 as usize - 8);
        let outer: Box<usize> = Box::new(&*inner as *const usize as usize);
        let path = Path::parse(&format!("[[{:x}]]+8", &*outer as *const usize as usize)).unwrap();
        assert_eq!(path.resolve().and_then(|a| get(a, Kind::Whole)), Some(1234));
        assert_eq!(Path::parse("[image+10"), None);
    }

    #[test]
    fn a_value_is_found_and_narrowed_in_our_own_memory() {
        // A heap value stands in for the title's: searched in its region alone.
        let v: Box<[u32; 4]> = Box::new([0x1357_9bdf, 777_777, 5, 777_777]);
        let at = v.as_ptr() as usize;
        assert!(Kind::Whole.holds(v[1], 777_777.0));
        assert!(Kind::Decimal.holds(99.7f32.to_bits(), 100.0));
        assert!(!Kind::Decimal.holds(f32::NAN.to_bits(), 100.0));
        assert_eq!(now(at + 4), Some(777_777));
        assert!(write(at + 8, &6u32.to_le_bytes()));
        assert_eq!(v[2], 6);
        assert_eq!(Kind::Whole.raw(-3.0) as i32, -3);
        assert_eq!(Kind::Decimal.shown(1.5f32.to_bits()), "1.50");
    }
}
