//! The F8 cheats menu, drawn in the F1 menu's box (the engine shows the lines sent through the mod API): a search of the title's memory for a value,
//! the values kept from it (set, frozen), and the lines mods added (`crate::cheats`).
//!
//! How a value is found: type what the game shows (the money, the health) and press Enter; spend or lose
//! some, type the new value, Enter again; a few searches leave one place. Enter on it keeps it; on a kept
//! value Enter sets the number typed, Left/Right freezes it (infinite health), Delete forgets it.
//! When nothing is typed, the lines CHANGED, UNCHANGED, WENT UP and WENT DOWN narrow by how it moved.
//! The cheats of the table (`cheats.txt` in the mods folder) come first, by name: Enter sets the number
//! typed (or turns a switch on and off), Left/Right freezes.

use std::sync::atomic::Ordering;
use std::sync::{Mutex, OnceLock};
use std::time::Duration;

use windows_sys::Win32::UI::Input::KeyboardAndMouse::{
    GetAsyncKeyState, VK_BACK, VK_DELETE, VK_DOWN, VK_END, VK_ESCAPE, VK_HOME, VK_F1, VK_F8, VK_LEFT, VK_NEXT, VK_OEM_MINUS,
    VK_OEM_PERIOD, VK_PRIOR, VK_RETURN, VK_RIGHT, VK_UP,
};
use windows_sys::Win32::UI::WindowsAndMessaging::{GetForegroundWindow, GetWindowThreadProcessId};

use crate::ui::{Line, ROWS, Tone, title_line};
use crate::cheats::{self, CHEATS_OPEN, Kind, Narrow};
use crate::trainer;
use crate::trainer::more::{self, Ask, Toggle};

/// The places listed one by one once a search has this many or fewer.
const LISTED: usize = 8;
/// Fixed label column. The remaining page width is for status and values.
const LABEL_COLUMNS: usize = 38;

/// Keys pressed, gathered every 10 ms (as the F1 menu's): F8, the arrows, Enter, Esc, Backspace,
/// Delete, Page Up/Down, the digits of the top row, the letters, '.' and '-'. (The keypad's digits mark problems.)
fn watched_keys() -> Vec<u16> {
    let mut watched: Vec<u16> = vec![VK_F8, VK_F1, VK_UP, VK_DOWN, VK_LEFT, VK_RIGHT, VK_RETURN, VK_ESCAPE, VK_BACK, VK_DELETE, VK_OEM_PERIOD, VK_OEM_MINUS, VK_PRIOR, VK_NEXT, VK_HOME, VK_END];
    watched.extend(0x30..=0x39);
    watched.extend(0x41..=0x5A);
    watched
}

/// A key the page uses (the overlay's keyboard hook takes these from the game while the page is open).
pub(crate) fn watched(vk: u16) -> bool {
    static W: OnceLock<Vec<u16>> = OnceLock::new();
    W.get_or_init(watched_keys).contains(&vk)
}

/// A key pressed, from the overlay's keyboard hook.
pub(crate) fn push_key(vk: u16) {
    keys().lock().unwrap_or_else(|e| e.into_inner()).push(vk);
}

fn keys() -> &'static Mutex<Vec<u16>> {
    static KEYS: OnceLock<Mutex<Vec<u16>>> = OnceLock::new();
    KEYS.get_or_init(|| {
        let _ = std::thread::Builder::new().name("cheats menu keys".into()).spawn(|| {
            let watched = watched_keys();
            let mut was = vec![false; watched.len()];
            loop {
                std::thread::sleep(Duration::from_millis(10));
                let mut process = 0;
                // SAFETY: plain queries; room for the answer.
                unsafe { GetWindowThreadProcessId(GetForegroundWindow(), &mut process) };
                let ours = process == std::process::id();
                for (i, &vk) in watched.iter().enumerate() {
                    // SAFETY: a plain query. The low bit: pressed since the last query, for presses shorter than
                    // 10 ms (keys sent by a program) that the poll would miss.
                    let state = unsafe { GetAsyncKeyState(i32::from(vk)) };
                    let down = ours && state < 0;
                    if ours && (down && !was[i] || !down && state & 1 != 0) {
                        // Only F8 while closed: the other keys are the game's then.
                        // (With the overlay's hook, the hook hands over the keys of an open page.)
                        if vk == VK_F8 || CHEATS_OPEN.load(Ordering::Relaxed) && !crate::overlay::HOOKING.load(Ordering::Relaxed) {
                            keys().lock().unwrap_or_else(|e| e.into_inner()).push(vk);
                        }
                    }
                    was[i] = down;
                }
            }
        });
        Mutex::new(Vec::new())
    })
}

/// A line that can be picked.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
enum Row {
    /// The trainer's lines (`crate::trainer`), by section ([`SECTIONS`]).
    Trainer(T),
    Table(usize),
    Kind,
    Value,
    New,
    Narrow(u8),
    Place(usize),
    Kept(usize),
    Mod(usize),
}

/// A line of the trainer.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
enum T {
    /// One of `trainer::Switch::ALL` (kept for the next start).
    Switch(u8),
    /// One of `more::Toggle::ALL`.
    Toggle(u8),
    Run,
    Heal,
    Wanted,
    AllowWeapons,
    GameHealth,
    GiveAll,
    Weapon,
    Vehicle,
    Car,
    Repair,
    Flip,
    Boost,
    Brake,
    Sunrise,
    Midnight,
    StopAdult,
    Waypoint,
    Ahead,
    SavePlace,
    Place,
    Hour,
    Weather,
    NextWeather,
    Slow,
    Density,
    ArmAll,
    Riot,
    AttackMe,
    LaunchCars,
    LaunchPeople,
    SpawnNpc,
    ClearSpawnedNpcs,
    Clear,
    Bodyguards,
    ExplodeCars,
    Explosion,
    PopHeads,
    HandsUp,
    Cower,
    /// The wind's speed (the game's own, then 0 to 40 m/s).
    Wind,
    CarMine,
    UnlockCars,
    PutOutFires,
    CallOffPolice,
    DryOff,
    /// Money in the pocket: 10,000, or a million.
    Money(bool),
    /// One of the final game's 62 cheats ([`GAME_CHEATS`]), picked with Left/Right.
    GameCheat,
}

/// What a game cheat does here (docs/GAME-CHEATS.md): this build's own cheat table has 16 entries, so most of the
/// final game's 62 are the trainer's own lines doing the same or nearly; the rest say why not yet.
#[derive(Clone, Copy)]
enum Gc {
    /// One of the game's own effects, through the trainer.
    Game(trainer::Action),
    /// A trainer switch (`trainer::Switch::ALL`).
    Switch(u8),
    /// A trainer toggle (`more::Toggle::ALL`).
    Toggle(u8),
    Ask(Ask),
    /// The first weapon whose name has this word.
    Weapon(&'static str),
    /// The first vehicle whose name has this word.
    Vehicle(&'static str),
    /// The clock three hours on.
    Later,
    /// Not done yet: why.
    No(&'static str),
}

const NO_BUILD: Gc = Gc::No("NOT IN THIS BUILD YET");
const NO_AMMO: Gc = Gc::No("AMMO TYPES: COMING");
const NO_FILTER: Gc = Gc::No("SCREEN FILTERS: COMING");

/// The final game's 62 story cheats, in its order (the save editor's list), and what each does here.
const GAME_CHEATS: [(&str, Gc); 62] = [
    ("$250,000", Gc::Ask(Ask::AddMoney(250_000))),
    ("DRUNK", Gc::Toggle(12)),
    ("RAISE HEAT LEVEL", NO_BUILD),
    ("RAISE WANTED LEVEL", Gc::Game(trainer::Action::WantedStep(true))),
    ("SUPER JUMP", Gc::Toggle(8)),
    ("UNLIMITED FOCUS", NO_BUILD),
    ("NO FALL DAMAGE", Gc::Toggle(3)),
    ("PARACHUTE", Gc::Weapon("PARACHUTE")),
    ("BODY ARMOR", Gc::Game(trainer::Action::GameHealth)),
    ("REPAIR VEHICLE", Gc::Game(trainer::Action::RepairCar)),
    ("UNLIMITED NITROUS", NO_BUILD),
    ("MAX AMMO", Gc::Ask(Ask::GiveAllWeapons)),
    ("INFINITE AMMO", Gc::Switch(1)),
    ("NO RELOAD", Gc::Switch(1)),
    ("ALL EXPLOSIVE WEAPONS", Gc::Ask(Ask::GiveAllWeapons)),
    ("INCENDIARY AMMO", NO_AMMO),
    ("EXPLODING BOTTLES", NO_AMMO),
    ("EXPLOSIVE SHOTGUN", NO_AMMO),
    ("HAUNERS H-AT", NO_BUILD),
    ("ATTACK FORCE", Gc::Ask(Ask::Bodyguards)),
    ("EXPLODING BALLS", NO_AMMO),
    ("VEHICLE FORCE", NO_BUILD),
    ("INTERSTATE AMBULANCE", Gc::Vehicle("AMBULANCE")),
    ("AIRBOAT 09", Gc::Vehicle("AIRBOAT")),
    ("BRAVADO BANSHEE", Gc::Vehicle("BANSHEE")),
    ("TUFF BMX", Gc::Vehicle("BMX")),
    ("MAIBATSU BOOMAZOOM", Gc::Vehicle("BOOMAZOOM")),
    ("NAGASAKI CARBON RS", Gc::Vehicle("CARBON")),
    ("'65 VAPID DOMINATOR", Gc::Vehicle("DOMINATOR")),
    ("PROGEN EMERUS", Gc::Vehicle("EMERUS")),
    ("INFLATABLE FLAMINGO", Gc::Vehicle("FLAMINGO")),
    ("MTL PUMPER", Gc::Vehicle("PUMPER")),
    ("VAPID STANIER G2 TAXI", Gc::Vehicle("TAXI")),
    ("HAUNERS P-996 LAZER", Gc::Vehicle("LAZER")),
    ("HVY BULLDOZER", Gc::Vehicle("BULLDOZER")),
    ("LAPWING MALLARD", Gc::Vehicle("MALLARD")),
    ("BRIMSTONE GOLFER", Gc::Vehicle("GOLFER")),
    ("HAUNERS RHINO TANK", Gc::Vehicle("RHINO")),
    ("MAIBATSU SANCHEZ", Gc::Vehicle("SANCHEZ")),
    ("NAGASAKI SEA SPARROW", Gc::Vehicle("SPARROW")),
    ("SPEEDER 700 GT", Gc::Vehicle("SPEEDER")),
    ("TRUFFADE THRAX", Gc::Vehicle("THRAX")),
    ("WESTERN ZOMBIE BOBBER", Gc::Vehicle("ZOMBIE")),
    ("MOVE TIME FORWARD", Gc::Later),
    ("PAUSE TIME OF DAY", Gc::Toggle(1)),
    ("CYCLE WEATHER", Gc::Game(trainer::Action::NextWeather)),
    ("GOLDEN HOUR", NO_FILTER),
    ("POWDERED SUGAR", NO_FILTER),
    ("PINHOLE", NO_FILTER),
    ("NEON JUNGLE", NO_FILTER),
    ("YESTERYEAR", NO_FILTER),
    ("CATACLYSM", NO_FILTER),
    ("VIDEOTAPE", NO_FILTER),
    ("DARK MIRROR", NO_FILTER),
    ("MIGRAINE", NO_FILTER),
    ("DOLLHOUSE", NO_FILTER),
    ("BUBBLEGUM", NO_FILTER),
    ("FAST FORWARD", NO_FILTER),
    ("FISHEYE", NO_FILTER),
    ("FADED GLORY", NO_FILTER),
    ("PIXEL ART", NO_FILTER),
    ("HELLSCAPE", NO_FILTER),
];

/// The first entry of a list whose name has `word` (case not minded).
fn named<H: Copy>(list: &[(H, String)], word: &str) -> Option<H> {
    list.iter().find(|x| x.1.to_ascii_uppercase().contains(word)).map(|x| x.0)
}

/// The trainer's sections, in the menu's order.
const SECTIONS: [(&str, &[T]); 9] = [
    ("PLAYER", &[T::Switch(0), T::Switch(1), T::Switch(2), T::Switch(3), T::Toggle(0), T::Toggle(3), T::Toggle(4), T::Toggle(5), T::Toggle(8), T::Toggle(16), T::Toggle(19), T::Toggle(17), T::Toggle(18), T::Toggle(12), T::Toggle(13), T::Toggle(14), T::Money(false), T::Money(true), T::Run, T::Heal, T::DryOff, T::Wanted, T::CallOffPolice, T::AllowWeapons, T::GameHealth]),
    ("WEAPONS", &[T::GiveAll, T::Weapon]),
    ("VEHICLES", &[T::Vehicle, T::Car, T::Repair, T::Flip, T::Boost, T::Brake, T::Toggle(23), T::Toggle(2), T::Toggle(10), T::Toggle(6), T::Toggle(7), T::Toggle(9), T::Toggle(11), T::CarMine, T::UnlockCars]),
    ("TELEPORT", &[T::Waypoint, T::Ahead, T::SavePlace, T::Place]),
    ("WORLD", &[T::Density, T::Hour, T::Sunrise, T::Midnight, T::Toggle(1), T::Weather, T::NextWeather, T::Wind, T::Slow, T::PutOutFires]),
    ("NPCS", &[T::SpawnNpc, T::ClearSpawnedNpcs]),
    ("CHAOS", &[T::ArmAll, T::Riot, T::AttackMe, T::Toggle(15), T::Toggle(22), T::Bodyguards, T::LaunchCars, T::LaunchPeople, T::ExplodeCars, T::Explosion, T::PopHeads, T::HandsUp, T::Cower, T::Clear]),
    ("18+ ADULTS ONLY: NUDITY", &[T::Toggle(20), T::Toggle(21), T::StopAdult]),
    ("GAME CHEATS (THE FINAL GAME'S 62)", &[T::GameCheat]),
];

/// The next index of a list of `len` (`by` steps, round).
fn round(i: usize, by: isize, len: usize) -> usize {
    if len == 0 {
        return 0;
    }
    let n = len as isize;
    (((i as isize + by) % n + n) % n) as usize
}

/// The first name after `i` starting with `letter` (round), else `i`.
fn jump(names: &[String], i: usize, letter: char) -> usize {
    (1..=names.len()).map(|k| (i + k) % names.len()).find(|&j| names[j].starts_with(letter)).unwrap_or(i)
}

fn section_of(row: Row) -> &'static str {
    match row {
        Row::Trainer(t) => SECTIONS.iter().find(|(_, lines)| lines.contains(&t)).map_or("TRAINER", |s| s.0),
        Row::Table(_) => "CHEATS.TXT",
        Row::Mod(_) => "MODS",
        Row::Kept(_) => "SAVED VALUES",
        _ => "MEMORY SEARCH",
    }
}

fn section_jump(rows: &[Row], at: Row, by: isize) -> Row {
    let mut groups = rows.to_vec();
    groups.dedup_by_key(|r| section_of(*r));
    let i = groups.iter().position(|&r| section_of(r) == section_of(at)).unwrap_or(0);
    groups.get(round(i, by, groups.len())).copied().unwrap_or(at)
}

fn section_line(text: &str) -> Line {
    let mut line = Line::new(Tone::Rule);
    line.push("  [", Tone::Muted);
    line.push(text, Tone::Section);
    line.push(" ]", Tone::Muted);
    line
}

fn value_tone(value: &str) -> Tone {
    match value {
        "ON" | "< ON >" => Tone::Live,
        "OFF" | "< OFF >" => Tone::Muted,
        "NOT IN THIS VERSION" | "NOT LOADED" => Tone::Locked,
        _ => Tone::Value,
    }
}

const NARROWS: [(&str, Narrow); 4] = [
    ("SEARCH AGAIN: CHANGED", Narrow::Changed),
    ("SEARCH AGAIN: UNCHANGED", Narrow::Unchanged),
    ("SEARCH AGAIN: WENT UP", Narrow::Up),
    ("SEARCH AGAIN: WENT DOWN", Narrow::Down),
];

pub(super) struct Page {
    at: Row,
    typed: String,
    kind: Kind,
    note: String,
    /// What was last drawn of the search (running, its share done, its places): drawn again when it moves.
    seen: (bool, u64, usize),
    /// The game's cheat car picked (0..8).
    car: u8,
    /// Picked in the lists: a vehicle, a weapon, a saved place, a weather (0: changing by itself).
    vehicle: usize,
    weapon: usize,
    place: usize,
    weather: usize,
    npc: usize,
    /// The game cheat picked ([`GAME_CHEATS`]).
    game: usize,
}

impl Page {
    pub(super) fn new() -> Page {
        let _ = keys();
        let at = Row::Trainer(T::Switch(0));
        Page { at, typed: String::new(), kind: Kind::Whole, note: String::new(), seen: (false, 0, 0), car: 0, vehicle: 0, weapon: 0, place: 0, weather: 0, npc: 0, game: 0 }
    }

    pub(super) fn open() -> bool {
        CHEATS_OPEN.load(Ordering::Relaxed)
    }

    fn value(&self) -> Option<f64> {
        self.typed.parse::<f64>().ok().filter(|v| v.is_finite())
    }

    fn rows_picked(&self) -> Vec<Row> {
        let mut out: Vec<Row> = SECTIONS.iter().flat_map(|(_, lines)| lines.iter().map(|&l| Row::Trainer(l))).collect();
        out.extend((0..cheats::table().len()).map(Row::Table));
        out.extend([Row::Kind, Row::Value, Row::New]);
        let found = cheats::search().found.lock().unwrap_or_else(|e| e.into_inner());
        if found.kind.is_some() {
            out.extend((0..NARROWS.len() as u8).map(Row::Narrow));
            if (1..=LISTED).contains(&found.at.len()) {
                out.extend((0..found.at.len()).map(Row::Place));
            }
        }
        drop(found);
        out.extend((0..cheats::kept().len()).map(Row::Kept));
        out.extend((0..cheats::mod_lines().len()).map(Row::Mod));
        out
    }

    fn step(&mut self, by: isize) {
        let rows = self.rows_picked();
        let i = rows.iter().position(|r| *r == self.at).unwrap_or(1) as isize;
        let n = rows.len() as isize;
        self.at = rows[((i + by) % n + n) as usize % rows.len()];
    }

    /// Runs the keys pressed since the last frame; true when the box must be drawn again.
    pub(super) fn frame(&mut self) -> bool {
        let s = cheats::search();
        let now = (
            s.running.load(Ordering::Relaxed),
            s.done_bytes.load(Ordering::Relaxed) * 20 / s.all_bytes.load(Ordering::Relaxed).max(1),
            s.found.lock().unwrap_or_else(|e| e.into_inner()).at.len(),
        );
        let mut changed = std::mem::replace(&mut self.seen, now) != now;
        if let Some(note) = trainer::take_note() {
            self.note = format!(" {note}");
            changed = true;
        }
        // Kept values (and the trainer's state) are read again for the box twice a second while it is shown.
        if Self::open() {
            static TICK: std::sync::atomic::AtomicU32 = std::sync::atomic::AtomicU32::new(0);
            changed |= TICK.fetch_add(1, Ordering::Relaxed).is_multiple_of(15);
        }
        let pressed = std::mem::take(&mut *keys().lock().unwrap_or_else(|e| e.into_inner()));
        for vk in pressed {
            changed = true;
            let open = Self::open();
            if vk == VK_F8 || (open && vk == VK_ESCAPE) {
                cheats::set_open(!open && vk == VK_F8);
                if !open {
                    crate::api::close_settings();
                }
                self.note.clear();
                continue;
            }
            if vk == VK_F1 {
                // The settings take the box.
                cheats::set_open(false);
                continue;
            }
            if !open {
                continue;
            }
            self.key(vk);
        }
        changed
    }

    fn key(&mut self, vk: u16) {
        match vk {
            VK_HOME | VK_END => {
                let rows = self.rows_picked();
                self.at = section_jump(&rows, self.at, if vk == VK_HOME { -1 } else { 1 });
                self.typed.clear();
                self.note.clear();
            }
            VK_UP => self.step(-1),
            VK_DOWN => self.step(1),
            VK_PRIOR | VK_NEXT => {
                let by = if vk == VK_PRIOR { -10 } else { 10 };
                if !self.list_step(by) {
                    self.step(by.signum() * 5);
                }
            }
            // A letter jumps in the lists (vehicles, weapons, places); elsewhere W watches the kept values.
            0x41..=0x5A if self.list_jump(char::from(vk as u8)) => {}
            0x30..=0x39 => self.typed.push(char::from(vk as u8)),
            VK_OEM_PERIOD if !self.typed.contains('.') => self.typed.push('.'),
            VK_OEM_MINUS if self.typed.is_empty() => self.typed.push('-'),
            VK_BACK => {
                self.typed.pop();
            }
            VK_LEFT | VK_RIGHT => match self.at {
                Row::Trainer(T::Run) => {
                    trainer::set_run_speed(trainer::next_run_speed(if vk == VK_LEFT { -1 } else { 1 }));
                    self.note = format!(" RUN SPEED {:.2}X", trainer::run_speed());
                }
                Row::Trainer(T::Wanted) => {
                    trainer::act(trainer::Action::WantedStep(vk == VK_RIGHT));
                    self.note = format!(" A WANTED STAR {}...", if vk == VK_RIGHT { "UP" } else { "DOWN" });
                }
                Row::Trainer(T::Car) => {
                    let n = trainer::CHEAT_CARS.len() as u8;
                    self.car = if vk == VK_RIGHT { (self.car + 1) % n } else { (self.car + n - 1) % n };
                }
                Row::Trainer(T::Hour) => {
                    let h = more::hour().unwrap_or(12);
                    self.ask(Ask::Hour(if vk == VK_RIGHT { (h + 1) % 24 } else { (h + 23) % 24 }));
                }
                Row::Trainer(T::Density) => {
                    more::step_density(if vk == VK_RIGHT { 1 } else { -1 });
                }
                Row::Trainer(T::Wind) => more::step_wind(if vk == VK_RIGHT { 1 } else { -1 }),
                Row::Trainer(T::Slow) => {
                    more::step_slow(if vk == VK_RIGHT { 1 } else { -1 });
                    self.note = format!(" GAME SPEED {:.2}X", more::slow());
                }
                Row::Trainer(T::Switch(i)) => self.trainer_switch(i),
                Row::Trainer(T::Toggle(i)) => self.toggle(i),
                Row::Trainer(_) => {
                    self.list_step(if vk == VK_RIGHT { 1 } else { -1 });
                }
                Row::Kind => {
                    self.kind = if self.kind == Kind::Whole { Kind::Decimal } else { Kind::Whole };
                    cheats::forget();
                }
                Row::Kept(i) => self.freeze(i),
                Row::Table(i) => self.freeze_cheat(i),
                _ => {}
            },
            VK_DELETE => {
                if let Row::Kept(i) = self.at {
                    let mut kept = cheats::kept();
                    if i < kept.len() {
                        kept.remove(i);
                    }
                    drop(kept);
                    self.at = Row::Value;
                }
            }
            VK_RETURN => self.enter(),
            // W: which instructions write the kept values (the debug registers, up to four places).
            0x57 if !matches!(self.at, Row::Trainer(_)) => {
                if crate::cheatwatch::watching() {
                    crate::cheatwatch::stop();
                    self.note = "WATCH STOPPED".to_owned();
                } else {
                    let places: Vec<(usize, usize)> = cheats::kept().iter().take(4).map(|k| (k.at, 4)).collect();
                    if places.is_empty() {
                        self.note = "KEEP A VALUE FIRST, THEN W WATCHES WHAT WRITES IT".to_owned();
                    } else {
                        crate::cheatwatch::watch(&places, crate::cheatwatch::On::Write);
                        self.note = format!("WATCHING {} PLACES: CHANGE THE VALUE IN THE GAME (LOG)", places.len());
                    }
                }
            }
            _ => {}
        }
    }

    fn enter(&mut self) {
        let s = cheats::search();
        if s.running.load(Ordering::Relaxed) {
            self.note = "STILL SEARCHING: WAIT FOR IT".to_owned();
            return;
        }
        match self.at {
            Row::Trainer(T::Run) => {
                trainer::set_run_speed(trainer::next_run_speed(1));
                self.note = format!(" RUN SPEED {:.2}X", trainer::run_speed());
            }
            Row::Trainer(T::Heal) => {
                trainer::act(trainer::Action::Heal);
                self.note = " HEALING...".to_owned();
            }
            Row::Trainer(T::Wanted) => {
                let n = if self.typed.is_empty() { Some(0) } else { self.typed.parse::<u32>().ok().filter(|n| *n <= 6) };
                match n {
                    Some(n) => {
                        trainer::act(trainer::Action::Wanted(n));
                        self.note = if n == 0 { " CLEARING THE WANTED LEVEL...".to_owned() } else { format!(" WANTED LEVEL {n}...") };
                    }
                    None => self.note = " TYPE 0 TO 6 (NOTHING TYPED CLEARS IT)".to_owned(),
                }
                self.typed.clear();
            }
            Row::Trainer(T::AllowWeapons) => {
                trainer::act(trainer::Action::AllowWeapons);
                self.note = " ALLOWING WEAPONS HERE...".to_owned();
            }
            Row::Trainer(T::GameHealth) => {
                trainer::act(trainer::Action::GameHealth);
                self.note = " THE GAME'S HEALTH CHEAT...".to_owned();
            }
            Row::Trainer(T::NextWeather) => {
                trainer::act(trainer::Action::NextWeather);
                self.note = " THE NEXT WEATHER...".to_owned();
            }
            Row::Trainer(T::Car) => {
                trainer::act(trainer::Action::SpawnCar(self.car));
                self.note = format!(" CAR {}...", self.car + 1);
            }
            Row::Trainer(T::GameCheat) => self.game_cheat(),
            Row::Trainer(T::Repair) => {
                trainer::act(trainer::Action::RepairCar);
                self.note = " REPAIRING THE VEHICLE...".to_owned();
            }
            Row::Trainer(T::Switch(i)) => self.trainer_switch(i),
            Row::Trainer(T::Toggle(i)) => self.toggle(i),
            Row::Trainer(T::GiveAll) => self.ask(Ask::GiveAllWeapons),
            Row::Trainer(T::Weapon) => {
                let w = more::weapons().get(self.weapon).map(|w| w.0);
                match w {
                    Some(h) => self.ask(Ask::GiveWeapon(h)),
                    None => self.note = " THE WEAPONS LIST LOADS ONCE YOU ARE IN THE WORLD".to_owned(),
                }
            }
            Row::Trainer(T::Vehicle) => {
                let v = more::vehicles().get(self.vehicle).map(|v| v.0);
                match v {
                    Some(h) => self.ask(Ask::SpawnVehicle(h)),
                    None => self.note = " THE VEHICLES LIST LOADS ONCE YOU ARE IN THE WORLD".to_owned(),
                }
            }
            Row::Trainer(T::Flip) => self.ask(Ask::Flip),
            Row::Trainer(T::Boost) => self.ask(Ask::Boost),
            Row::Trainer(T::Brake) => self.ask(Ask::Brake),
            Row::Trainer(T::Sunrise) => self.ask(Ask::Hour(6)),
            Row::Trainer(T::Midnight) => self.ask(Ask::Hour(0)),
            Row::Trainer(T::StopAdult) => {
                more::set(Toggle::NakedMe, false);
                more::set(Toggle::NakedWorld, false);
                self.note = " BOTH SWITCHES OFF. EXISTING OUTFITS MAY NEED A RELOAD.".to_owned();
            }
            Row::Trainer(T::Waypoint) => self.ask(Ask::ToWaypoint),
            Row::Trainer(T::Ahead) => self.ask(Ask::Ahead),
            Row::Trainer(T::SavePlace) => self.ask(Ask::SavePlace),
            Row::Trainer(T::Place) => {
                let n = more::places().len();
                if self.place < n {
                    self.ask(Ask::GoPlace(self.place));
                } else {
                    self.note = " NO PLACES YET: SAVE ONE FIRST (OR EDIT TELEPORTS.TXT)".to_owned();
                }
            }
            Row::Trainer(T::Hour) => {
                match self.typed.parse::<u32>().ok().filter(|h| *h < 24) {
                    Some(h) => self.ask(Ask::Hour(h)),
                    None => self.note = " TYPE AN HOUR 0-23 THEN ENTER, OR LEFT/RIGHT".to_owned(),
                }
                self.typed.clear();
            }
            Row::Trainer(T::Weather) => {
                // The first is the weather changing by itself; then the game's types.
                let w = if self.weather == 0 { None } else { more::weathers().get(self.weather - 1).map(|w| w.0) };
                self.ask(Ask::Weather(w));
            }
            Row::Trainer(T::Density) => {
                more::step_density(1);
            }
            Row::Trainer(T::Slow) => {
                more::step_slow(1);
                self.note = format!(" GAME SPEED {:.2}X", more::slow());
            }
            Row::Trainer(T::ArmAll) => self.ask(Ask::ArmEveryone),
            Row::Trainer(T::Riot) => self.ask(Ask::Riot),
            Row::Trainer(T::AttackMe) => self.ask(Ask::EveryoneAttacksYou),
            Row::Trainer(T::LaunchCars) => self.ask(Ask::LaunchCars),
            Row::Trainer(T::LaunchPeople) => self.ask(Ask::LaunchPeople),
            Row::Trainer(T::SpawnNpc) => self.ask(Ask::SpawnNpc(self.npc as u8)),
            Row::Trainer(T::ClearSpawnedNpcs) => self.note = crate::story_npc::status(2).to_owned(),
            Row::Trainer(T::Clear) => self.ask(Ask::ClearArea),
            Row::Trainer(T::Bodyguards) => self.ask(Ask::Bodyguards),
            Row::Trainer(T::ExplodeCars) => self.ask(Ask::ExplodeCars),
            Row::Trainer(T::Explosion) => self.ask(Ask::ExplosionAhead),
            Row::Trainer(T::PopHeads) => self.ask(Ask::PopHeads),
            Row::Trainer(T::HandsUp) => self.ask(Ask::HandsUp),
            Row::Trainer(T::Cower) => self.ask(Ask::Cower),
            Row::Trainer(T::Wind) => more::step_wind(1),
            Row::Trainer(T::CarMine) => self.ask(Ask::CarMine),
            Row::Trainer(T::UnlockCars) => self.ask(Ask::UnlockCars),
            Row::Trainer(T::PutOutFires) => self.ask(Ask::PutOutFires),
            Row::Trainer(T::CallOffPolice) => self.ask(Ask::CallOffPolice),
            Row::Trainer(T::DryOff) => self.ask(Ask::DryOff),
            Row::Trainer(T::Money(big)) => {
                // The plain line takes any amount typed (a minus takes money away); 10,000 when none is.
                let typed = if big { None } else { self.typed.parse::<i64>().ok() };
                self.typed.clear();
                self.ask(Ask::AddMoney(typed.unwrap_or(if big { 1_000_000 } else { 10_000 })));
                if more::ask_available(Ask::AddMoney(0)) {
                    self.note = " IN YOUR POCKET; THE HUD SHOWS IT AT THE NEXT PICKUP OR LOAD. LOAD THIS SAVE WITH THE TRAINER ON".to_owned();
                }
            }
            Row::Table(i) => {
                let mut table = cheats::table();
                let Some(c) = table.get_mut(i) else { return };
                if let Some(v) = c.value {
                    // A switch: ON writes its value every frame.
                    c.frozen = if c.frozen.is_some() { None } else { Some(c.kind.raw(v)) };
                    self.note = format!("{} {}", c.name, if c.frozen.is_some() { "ON" } else { "OFF" });
                    return;
                }
                let Some(v) = self.value() else {
                    self.note = "TYPE A VALUE, THEN ENTER SETS IT (LEFT/RIGHT FREEZES)".to_owned();
                    return;
                };
                let raw = c.kind.raw(v);
                match c.path.resolve() {
                    Some(at) if cheats::put(at, c.kind, raw) => {
                        if c.frozen.is_some() {
                            c.frozen = Some(raw);
                        }
                        self.note = format!("{} SET TO {}", c.name, self.typed);
                    }
                    _ => self.note = format!("{}: NOT IN MEMORY NOW (LOAD THE WORLD FIRST)", c.name),
                }
                drop(table);
                self.typed.clear();
            }
            Row::Kind => {}
            Row::Value | Row::New => {
                let Some(v) = self.value() else {
                    self.note = "TYPE THE VALUE THE GAME SHOWS FIRST (0-9, . AND -)".to_owned();
                    return;
                };
                let has = s.found.lock().unwrap_or_else(|e| e.into_inner()).kind == Some(self.kind);
                if self.at == Row::New || !has {
                    cheats::first(self.kind, v);
                    self.note = format!("SEARCHING FOR {}", self.typed);
                } else {
                    cheats::narrow(Narrow::Equal(v));
                    self.note = format!("SEARCHING AGAIN FOR {}", self.typed);
                }
                self.typed.clear();
            }
            Row::Narrow(i) => {
                let (name, how) = NARROWS[usize::from(i)];
                cheats::narrow(how);
                self.note = name.to_owned();
            }
            Row::Place(i) => {
                let found = s.found.lock().unwrap_or_else(|e| e.into_inner());
                if let (Some(&at), Some(kind)) = (found.at.get(i), found.kind) {
                    drop(found);
                    let mut kept = cheats::kept();
                    if !kept.iter().any(|k| k.at == at) {
                        kept.push(cheats::Kept { at, kind, frozen: None });
                    }
                    self.note = "KEPT: ENTER ON IT SETS THE VALUE TYPED, LEFT/RIGHT FREEZES".to_owned();
                }
            }
            Row::Kept(i) => {
                let Some(v) = self.value() else {
                    self.note = "TYPE A VALUE, THEN ENTER SETS IT".to_owned();
                    return;
                };
                let mut kept = cheats::kept();
                if let Some(k) = kept.get_mut(i) {
                    let raw = k.kind.raw(v);
                    cheats::write(k.at, &raw.to_le_bytes());
                    if k.frozen.is_some() {
                        k.frozen = Some(raw);
                    }
                    self.note = format!("SET TO {}", self.typed);
                }
                self.typed.clear();
            }
            Row::Mod(i) => {
                if let Some(line) = cheats::mod_lines().get_mut(i) {
                    line.run();
                }
            }
        }
    }

    fn trainer_switch(&mut self, i: u8) {
        let Some(&s) = trainer::Switch::ALL.get(usize::from(i)) else { return };
        if !trainer::available(s) {
            self.note = format!(" {}: NOT IN THIS GAME VERSION", s.label());
            return;
        }
        let on = !trainer::is_on(s);
        trainer::set(s, on);
        self.note = format!(" {} {}{}", s.label(), if on { "ON" } else { "OFF" }, if trainer::status() == "READY" { "" } else { " (APPLIED ONCE THE GAME RUNS)" });
    }

    fn toggle(&mut self, i: u8) {
        let Some(&t) = Toggle::ALL.get(usize::from(i)) else { return };
        if !more::available(t) {
            self.note = format!(" {}: NOT IN THIS GAME VERSION", t.label());
            return;
        }
        let on = !more::is_on(t);
        more::set(t, on);
        self.note = format!(" {} {}", t.label(), if on { "ON" } else { "OFF" });
    }

    /// Enter on the game cheat picked: the game's effect, the trainer line doing the same, or why not yet.
    fn game_cheat(&mut self) {
        let (name, what) = GAME_CHEATS[self.game % GAME_CHEATS.len()];
        match what {
            Gc::Game(a) => {
                trainer::act(a);
                self.note = format!(" {name}...");
            }
            Gc::Switch(i) => self.trainer_switch(i),
            Gc::Toggle(i) => self.toggle(i),
            Gc::Ask(a) => {
                self.ask(a);
                if more::ask_available(a) {
                    self.note = format!(" {name}...");
                }
            }
            Gc::Weapon(word) => match named(&more::weapons(), word) {
                Some(h) => self.ask(Ask::GiveWeapon(h)),
                None => self.note = format!(" {name}: NO SUCH WEAPON IN THIS BUILD (OR THE LIST LOADS IN THE WORLD)"),
            },
            Gc::Vehicle(word) => match named(&more::vehicles(), word) {
                Some(h) => self.ask(Ask::SpawnVehicle(h)),
                None => self.note = format!(" {name}: NO SUCH VEHICLE IN THIS BUILD (OR THE LIST LOADS IN THE WORLD)"),
            },
            Gc::Later => match more::hour() {
                Some(h) => self.ask(Ask::Hour((h + 3) % 24)),
                None => self.note = " THE CLOCK IS READ ONCE YOU ARE IN THE WORLD".to_owned(),
            },
            Gc::No(why) => self.note = format!(" {name}: {why}"),
        }
    }

    fn ask(&mut self, a: Ask) {
        if !more::ask_available(a) {
            self.note = " NOT IN THIS GAME VERSION".to_owned();
            return;
        }
        trainer::act(trainer::Action::More(a));
        self.note = " ...".to_owned();
    }

    /// Left/Right (or Page Up/Down) in a list line; false when the line is not a list.
    fn list_step(&mut self, by: isize) -> bool {
        match self.at {
            Row::Trainer(T::Vehicle) => self.vehicle = round(self.vehicle, by, more::vehicles().len()),
            Row::Trainer(T::Weapon) => self.weapon = round(self.weapon, by, more::weapons().len()),
            Row::Trainer(T::SpawnNpc) => self.npc = round(self.npc, by, crate::story_npc::MODELS.len()),
            Row::Trainer(T::Place) => self.place = round(self.place, by, more::places().len()),
            Row::Trainer(T::Weather) => self.weather = round(self.weather, by, more::weathers().len() + 1),
            Row::Trainer(T::GameCheat) => self.game = round(self.game, by, GAME_CHEATS.len()),
            _ => return false,
        }
        true
    }

    /// A letter in a list line: the next name starting with it; false when the line is not a list.
    fn list_jump(&mut self, letter: char) -> bool {
        match self.at {
            Row::Trainer(T::Vehicle) => {
                let n: Vec<String> = more::vehicles().iter().map(|x| x.1.clone()).collect();
                self.vehicle = jump(&n, self.vehicle, letter);
            }
            Row::Trainer(T::Weapon) => {
                let n: Vec<String> = more::weapons().iter().map(|x| x.1.clone()).collect();
                self.weapon = jump(&n, self.weapon, letter);
            }
            Row::Trainer(T::Place) => {
                let n: Vec<String> = more::places().iter().map(|x| x.0.clone()).collect();
                self.place = jump(&n, self.place, letter);
            }
            Row::Trainer(T::GameCheat) => {
                let n: Vec<String> = GAME_CHEATS.iter().map(|x| x.0.to_owned()).collect();
                self.game = jump(&n, self.game, letter);
            }
            _ => return false,
        }
        true
    }

    /// The trainer's line: its name and what it shows.
    fn trainer_line(&self, t: T) -> Line {
        let off = || "NOT IN THIS VERSION".to_owned();
        let enter = |a: Ask| if more::ask_available(a) { "ENTER".to_owned() } else { off() };
        let pick = |i: usize, len: usize, name: Option<String>, what: &str| match name {
            Some(n) => format!("< {} >  {}/{len}", n.chars().take(30).collect::<String>(), i + 1),
            None => format!("{what} LOAD IN THE WORLD"),
        };
        let (name, shown): (&str, String) = match t {
            T::Run => ("RUN SPEED", if trainer::run_available() { format!("< {:.2}X >", trainer::run_speed()) } else { off() }),
            T::Heal => ("HEAL NOW", "ENTER".to_owned()),
            T::Wanted => (
                "WANTED LEVEL",
                format!("{}  < -1 +1 >  OR 0-6, ENTER", trainer::wanted_seen().map_or("?".to_owned(), |w| format!("NOW {w}"))),
            ),
            T::AllowWeapons => ("ALLOW WEAPONS HERE", "ENTER".to_owned()),
            T::GameHealth => ("HEALTH+ARMOUR+CAR (GAME CHEAT)", "ENTER".to_owned()),
            T::GiveAll => ("GIVE ALL WEAPONS", enter(Ask::GiveAllWeapons)),
            T::Weapon => {
                let w = more::weapons();
                ("GIVE WEAPON (A-Z JUMPS)", pick(self.weapon, w.len(), w.get(self.weapon).map(|x| x.1.clone()), "WEAPONS"))
            }
            T::Vehicle => {
                let v = more::vehicles();
                ("SPAWN VEHICLE (A-Z JUMPS)", pick(self.vehicle, v.len(), v.get(self.vehicle).map(|x| x.1.clone()), "VEHICLES"))
            }
            T::Car => ("SPAWN CAR (GAME CHEAT)", format!("< CAR {} OF {} >  ENTER", self.car + 1, trainer::CHEAT_CARS.len())),
            T::Repair => ("REPAIR MY CAR", "ENTER".to_owned()),
            T::Flip => ("FLIP MY CAR UPRIGHT", enter(Ask::Flip)),
            T::Boost => ("BOOST MY CAR", enter(Ask::Boost)),
            T::Brake => ("STOP MY CAR", enter(Ask::Brake)),
            T::Sunrise => ("EARLY MORNING", enter(Ask::Hour(6))),
            T::Midnight => ("MIDNIGHT", enter(Ask::Hour(0))),
            T::StopAdult => ("STOP BOTH EFFECTS", "ENTER".to_owned()),
            T::Waypoint => ("TO THE MAP WAYPOINT", enter(Ask::ToWaypoint)),
            T::Ahead => ("10 M AHEAD (THROUGH WALLS)", enter(Ask::Ahead)),
            T::SavePlace => ("SAVE THIS PLACE", enter(Ask::SavePlace)),
            T::Place => {
                let p = more::places();
                ("GO TO PLACE", if p.is_empty() { "NONE SAVED YET".to_owned() } else { pick(self.place, p.len(), p.get(self.place).map(|x| x.0.clone()), "") })
            }
            T::Hour => ("TIME OF DAY", more::hour().map_or("?".to_owned(), |h| format!("< {h:02}:00 >  OR 0-23, ENTER"))),
            T::Weather => {
                let w = more::weathers();
                let name = if self.weather == 0 { "CHANGES BY ITSELF".to_owned() } else { w.get(self.weather - 1).map_or("?".to_owned(), |x| x.1.clone()) };
                let held = more::held_weather().and_then(|h| w.iter().find(|x| x.0 == h).map(|x| x.1.clone()));
                ("WEATHER", format!("< {name} >  ENTER{}", held.map_or(String::new(), |h| format!("  (HELD: {h})"))))
            }
            T::NextWeather => ("NEXT WEATHER (GAME CHEAT)", "ENTER".to_owned()),
            T::GameCheat => {
                let (name, what) = GAME_CHEATS[self.game % GAME_CHEATS.len()];
                let state = match what {
                    Gc::No(why) => why.to_owned(),
                    Gc::Switch(i) => trainer::Switch::ALL.get(usize::from(i)).map_or(String::new(), |&s| if trainer::is_on(s) { "ON".to_owned() } else { "OFF".to_owned() }),
                    Gc::Toggle(i) => Toggle::ALL.get(usize::from(i)).map_or(String::new(), |&t| if more::is_on(t) { "ON".to_owned() } else { "OFF".to_owned() }),
                    _ => "ENTER".to_owned(),
                };
                ("GAME CHEATS (A-Z JUMPS)", format!("< {name} >  {}/{}  {state}", self.game + 1, GAME_CHEATS.len()))
            }
            T::Density => ("PEOPLE AND TRAFFIC (MORE FPS WHEN LOWER)", if more::density_available() { format!("< {:.0}% >", more::density() * 100.0) } else { off() }),
            T::Slow => ("GAME SPEED (SLOW MOTION)", if more::slow_available() { format!("< {:.2}X >", more::slow()) } else { off() }),
            T::ArmAll => ("ARM EVERYONE AROUND", enter(Ask::ArmEveryone)),
            T::Riot => ("RIOT: EVERYONE FIGHTS", enter(Ask::Riot)),
            T::AttackMe => ("EVERYONE ATTACKS YOU", enter(Ask::EveryoneAttacksYou)),
            T::LaunchCars => ("THROW THE CARS AROUND UP", enter(Ask::LaunchCars)),
            T::LaunchPeople => ("THROW THE PEOPLE AROUND UP", enter(Ask::LaunchPeople)),
            T::SpawnNpc => ("SPAWN NPC NEARBY", format!("< {} >  {}", crate::story_npc::MODELS[self.npc], crate::story_npc::status(0))),
            T::ClearSpawnedNpcs => ("REMOVE SPAWNED NPCS", "ENTER".to_owned()),
            T::Clear => ("CLEAR THE AREA", enter(Ask::ClearArea)),
            T::Bodyguards => ("BODYGUARDS (3 PEOPLE NEAR)", enter(Ask::Bodyguards)),
            T::ExplodeCars => ("BLOW UP THE CARS AROUND", enter(Ask::ExplodeCars)),
            T::Explosion => ("EXPLOSION AHEAD", enter(Ask::ExplosionAhead)),
            T::PopHeads => ("POP THE HEADS AROUND", enter(Ask::PopHeads)),
            T::HandsUp => ("HANDS UP, EVERYONE AROUND", enter(Ask::HandsUp)),
            T::Cower => ("EVERYONE AROUND COWERS", enter(Ask::Cower)),
            T::Wind => (
                "WIND",
                if !more::wind_available() {
                    off()
                } else {
                    more::wind().map_or("< THE WEATHER'S OWN >".to_owned(), |w| format!("< {w:.0} M/S >"))
                },
            ),
            T::CarMine => ("MAKE THIS CAR YOURS", enter(Ask::CarMine)),
            T::UnlockCars => ("UNLOCK THE CARS AROUND", enter(Ask::UnlockCars)),
            T::PutOutFires => ("PUT OUT THE FIRES AROUND", enter(Ask::PutOutFires)),
            T::CallOffPolice => ("CALL OFF THE POLICE REPORTS", enter(Ask::CallOffPolice)),
            T::DryOff => ("DRY OFF", enter(Ask::DryOff)),
            T::Money(true) => ("MONEY +$1,000,000", enter(Ask::AddMoney(0))),
            T::Money(false) => (
                "MONEY: TYPE AN AMOUNT (- TAKES)",
                if more::ask_available(Ask::AddMoney(0)) {
                    if self.typed.is_empty() { "ENTER: +$10,000".to_owned() } else { format!("ENTER: {}", self.typed) }
                } else {
                    off()
                },
            ),
            T::Toggle(i) => {
                let t = Toggle::ALL[usize::from(i)];
                (t.label(), (if !more::available(t) { "NOT IN THIS VERSION" } else if more::is_on(t) { "< ON >" } else { "< OFF >" }).to_owned())
            }
            T::Switch(i) => {
                let s = trainer::Switch::ALL[usize::from(i)];
                let shown = if !trainer::available(s) {
                    "NOT IN THIS VERSION"
                } else if trainer::is_on(s) {
                    "< ON >"
                } else {
                    "< OFF >"
                };
                (s.label(), shown.to_owned())
            }
        };
        self.line(Row::Trainer(t), name, &shown)
    }

    fn freeze_cheat(&mut self, i: usize) {
        let mut table = cheats::table();
        let Some(c) = table.get_mut(i) else { return };
        c.frozen = match c.frozen {
            Some(_) => None,
            None => match (self.typed.parse::<f64>(), c.value) {
                (Ok(v), _) | (Err(_), Some(v)) => Some(c.kind.raw(v)),
                (Err(_), None) => c.path.resolve().and_then(|at| cheats::get(at, c.kind)),
            },
        };
        self.note = if c.frozen.is_some() { format!("{} FROZEN", c.name) } else { format!("{} NO LONGER FROZEN", c.name) };
    }

    fn freeze(&mut self, i: usize) {
        let mut kept = cheats::kept();
        let Some(k) = kept.get_mut(i) else { return };
        k.frozen = match k.frozen {
            Some(_) => None,
            None => match self.typed.parse::<f64>() {
                Ok(v) => Some(k.kind.raw(v)),
                Err(_) => cheats::now(k.at),
            },
        };
        self.note = if k.frozen.is_some() { "FROZEN: WRITTEN AGAIN EVERY FRAME".to_owned() } else { "NO LONGER FROZEN".to_owned() };
    }

    fn line(&self, row: Row, text: &str, value: &str) -> Line {
        let picked = row == self.at;
        let mut line = Line::new(if picked { Tone::Bar } else { Tone::Back });
        line.push(if picked { "> " } else { "  " }, Tone::Cursor);
        let label_columns = LABEL_COLUMNS.min(crate::ui::COLUMNS.saturating_sub(2 + value.chars().count()));
        let label: String = text.chars().take(label_columns).collect();
        line.push(&format!("{label:<label_columns$}"), if picked { Tone::Picked } else { Tone::Label });
        line.push(value, value_tone(value));
        line
    }

    /// The box's lines (as many as the F1 menu's).
    pub(super) fn rows(&self) -> Vec<Line> {
        let status = trainer::status();
        let mut context = Line::plain(" STORY  /  ", Tone::Muted, Tone::Back);
        context.push(section_of(self.at), Tone::Section);
        let gap = crate::ui::COLUMNS.saturating_sub(context.text.len() + status.len() + 1);
        context.push(&" ".repeat(gap), Tone::Muted);
        context.push(status, if status == "READY" { Tone::Live } else { Tone::Changed });
        let mut out = vec![
            title_line(crate::TITLE, "F8 / ESC  CLOSE"),
            context,
            Line::plain(" HOME / END  CHANGE SECTION     UP / DOWN  SELECT", Tone::Muted, Tone::Back),
        ];
        for (section, lines) in SECTIONS {
            out.push(section_line(section));
            for &l in lines {
                out.push(self.trainer_line(l));
            }
        }
        out.push(Line::new(Tone::Back));
        let table: Vec<(String, Option<usize>, cheats::Kind, Option<f64>, bool)> =
            cheats::table().iter().map(|c| (c.name.clone(), c.path.resolve(), c.kind, c.value, c.frozen.is_some())).collect();
        if !table.is_empty() {
            out.push(section_line("CHEATS.TXT"));
            out.push(Line::plain(" ENTER SETS/SWITCHES   LEFT/RIGHT FREEZES", Tone::Muted, Tone::Back));
            for (i, (name, at, kind, value, frozen)) in table.iter().enumerate() {
                let name: String = name.chars().filter(|c| c.is_ascii()).take(28).collect();
                let shown = match (value, at) {
                    (Some(_), _) => (if *frozen { "< ON >" } else { "< OFF >" }).to_owned(),
                    (None, Some(a)) => {
                        let v = cheats::get(*a, *kind).map_or("?".to_owned(), |r| kind.shown(r));
                        if *frozen { format!("{v}  FROZEN") } else { v }
                    }
                    (None, None) => "NOT LOADED".to_owned(),
                };
                out.push(self.line(Row::Table(i), &name, &shown));
            }
            out.push(Line::new(Tone::Back));
        }
        let s = cheats::search();
        let running = s.running.load(Ordering::Relaxed);
        let found = s.found.lock().unwrap_or_else(|e| e.into_inner());
        out.push(section_line("MEMORY SEARCH"));
        out.push(Line::plain(" TYPE THE VALUE THE GAME SHOWS, THEN ENTER", Tone::Muted, Tone::Back));
        out.push(self.line(Row::Kind, "KIND OF VALUE", &format!("< {} >", self.kind.name())));
        out.push(self.line(Row::Value, "VALUE (TYPE IT)", &format!("{}_", self.typed)));
        out.push(self.line(Row::New, "NEW SEARCH", ""));
        let status = if running {
            let share = s.done_bytes.load(Ordering::Relaxed) * 100 / s.all_bytes.load(Ordering::Relaxed).max(1);
            format!("  SEARCHING... {share}%")
        } else if found.too_many {
            "  TOO MANY PLACES: SEARCH FOR A RARER VALUE".to_owned()
        } else if found.kind.is_some() {
            format!("  {} PLACES HOLD IT", found.at.len())
        } else {
            "  NO SEARCH YET".to_owned()
        };
        out.push(Line::plain(&status, if running { Tone::Note } else { Tone::Muted }, Tone::Back));
        if let Some(kind) = found.kind {
            for (i, (name, _)) in NARROWS.iter().enumerate() {
                out.push(self.line(Row::Narrow(i as u8), name, ""));
            }
            if (1..=LISTED).contains(&found.at.len()) {
                for (i, &at) in found.at.iter().enumerate() {
                    let v = cheats::now(at).map_or("?".to_owned(), |r| kind.shown(r));
                    out.push(self.line(Row::Place(i), &format!("PLACE {at:X}"), &format!("{v}  ENTER KEEPS")));
                }
            }
        }
        drop(found);
        let kept = cheats::kept().clone();
        if !kept.is_empty() {
            out.push(section_line("KEPT VALUES"));
            out.push(Line::plain(" ENTER SETS  LEFT/RIGHT FREEZES  DEL FORGETS  W WATCHES", Tone::Muted, Tone::Back));
            if crate::cheatwatch::watching() {
                let (total, hits) = crate::cheatwatch::hits();
                let (base, _) = cheats::image();
                let first: Vec<String> = hits.iter().take(3).map(|(rip, n)| format!("+{:X}x{n}", rip.wrapping_sub(base as u64))).collect();
                out.push(Line::plain(&format!("  WATCHING: {total} WRITES  {}", first.join(" ")), Tone::Note, Tone::Back));
            }
            for (i, k) in kept.iter().enumerate() {
                let v = cheats::now(k.at).map_or("?".to_owned(), |r| k.kind.shown(r));
                let frozen = if k.frozen.is_some() { "  FROZEN" } else { "" };
                out.push(self.line(Row::Kept(i), &format!("KEPT {} {:X}", i + 1, k.at), &format!("{v}{frozen}")));
            }
        }
        let mods: Vec<(String, Option<bool>)> = cheats::mod_lines().iter().map(|l| (l.name.clone(), l.on)).collect();
        if !mods.is_empty() {
            out.push(section_line("MODS"));
            for (i, (name, on)) in mods.iter().enumerate() {
                let v = match on {
                    Some(true) => "< ON >",
                    Some(false) => "< OFF >",
                    None => "ENTER",
                };
                let name: String = name.chars().filter(|c| c.is_ascii()).take(28).collect();
                out.push(self.line(Row::Mod(i), &name, v));
            }
        }
        // As many lines as the F1 menu's box: when more, the lines around the one picked are shown (the
        // three at the top stay), the note stays last.
        let total = ROWS + 9;
        let room = total - 2;
        if out.len() > room {
            let rest = out.split_off(3);
            let window = room - 3;
            let picked = rest.iter().position(|l| l.bg == Tone::Bar).unwrap_or(0);
            let start = picked.saturating_sub(window / 2).min(rest.len() - window);
            out.extend(rest.into_iter().skip(start).take(window));
        }
        while out.len() < total - 2 {
            out.push(Line::new(Tone::Back));
        }
        let hint = match self.at {
            Row::Trainer(T::Toggle(0)) => " WASD MOVE   SPACE / CTRL HEIGHT   SHIFT FAST   ALT SLOW",
            Row::Trainer(T::Toggle(23)) => " 58 KM/H + SPACE   CAMERA STEERS   W GAS   S DESCEND",
            Row::Trainer(T::StopAdult) => " DISABLES BOTH SWITCHES. RELOAD TO RESET OUTFITS.",
            _ => " F1  MOD LOADER     HOME / END  PREVIOUS / NEXT SECTION",
        };
        out.push(Line::plain(if self.note.is_empty() { hint } else { &self.note }, Tone::Note, Tone::Back));
        out.push(Line::plain(" ENTER ACTION  LEFT/RIGHT CHANGE  A-Z/PGUP/PGDN LISTS", Tone::Muted, Tone::Back));
        out
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn test_page(at: Row) -> Page {
        Page { at, typed: String::new(), kind: Kind::Whole, note: String::new(), seen: (false, 0, 0), car: 0, vehicle: 0, weapon: 0, place: 0, weather: 0, game: 0 }
    }

    #[test]
    fn section_keys_skip_empty_sections_and_wrap() {
        let start = Row::Trainer(T::Vehicle);
        let last = Row::Mod(0);
        let rows = [start, Row::Trainer(T::Brake), Row::Kind, Row::Value, last, Row::Mod(1)];
        assert_eq!(section_jump(&rows, rows[1], 1), Row::Kind);
        assert_eq!(section_jump(&rows, start, -1), last);
        assert_eq!(section_jump(&rows, rows[5], 1), start);
        assert_eq!(section_jump(&[], start, -1), start);
    }

    #[test]
    fn the_game_cheats_point_at_lines_that_exist() {
        let names: std::collections::HashSet<&str> = GAME_CHEATS.iter().map(|x| x.0).collect();
        assert_eq!(names.len(), 62, "62 different names");
        for (name, what) in GAME_CHEATS {
            assert!(name.chars().all(|c| c.is_ascii() && !c.is_ascii_lowercase()), "{name}: upper case, as the box draws");
            match what {
                Gc::Switch(i) => assert!(usize::from(i) < trainer::Switch::ALL.len(), "{name}"),
                Gc::Toggle(i) => assert!(usize::from(i) < Toggle::ALL.len(), "{name}"),
                _ => {}
            }
        }
        assert_eq!(GAME_CHEATS.iter().filter(|x| matches!(x.1, Gc::No(_))).count(), 25, "25 still to do, as docs/GAME-CHEATS.md counts");
    }

    #[test]
    fn menu_values_share_a_column_even_when_labels_differ_in_length() {
        let page = test_page(Row::Trainer(T::Switch(0)));
        let short = page.line(Row::Trainer(T::Switch(0)), "INVINCIBLE", "< ON >");
        let long = page.line(Row::Trainer(T::Switch(1)), "NEVER FALL OFF BIKES (NO WINDSCREEN)", "< ON >");
        let column = |line: &Line| line.text.find("< ON >").expect("value is visible");

        assert_eq!(column(&short), column(&long));
        assert!(short.text.len() <= crate::ui::COLUMNS);
        assert!(long.text.len() <= crate::ui::COLUMNS);
    }

    #[test]
    fn long_menu_values_remain_visible_by_using_the_available_label_space() {
        let page = test_page(Row::Trainer(T::GameCheat));
        let value = "< WESTERN ZOMBIE BOBBER > 44/62 ENTER";
        let line = page.line(Row::Trainer(T::GameCheat), "GAME CHEAT", value);

        assert!(line.text.ends_with(value));
        assert!(line.text.len() <= crate::ui::COLUMNS);
    }

    #[test]
    fn menu_states_use_distinct_live_off_and_unavailable_colors() {
        let page = test_page(Row::Trainer(T::Switch(0)));
        let on = page.line(Row::Trainer(T::Switch(0)), "INVINCIBLE", "< ON >");
        let off = page.line(Row::Trainer(T::Switch(1)), "INFINITE AMMO", "< OFF >");
        let unavailable = page.line(Row::Trainer(T::Toggle(0)), "NOCLIP", "NOT IN THIS VERSION");

        assert!(on.fg[on.text.find("< ON >").unwrap()..].iter().all(|&tone| tone == Tone::Live));
        assert!(off.fg[off.text.find("< OFF >").unwrap()..].iter().all(|&tone| tone == Tone::Muted));
        assert!(unavailable.fg[unavailable.text.find("NOT IN THIS VERSION").unwrap()..].iter().all(|&tone| tone == Tone::Locked));
    }

    #[test]
    fn section_rows_have_a_full_width_background_and_clear_label() {
        let line = section_line("MEMORY SEARCH");
        assert_eq!(line.bg, Tone::Rule);
        assert!(line.text.contains("[MEMORY SEARCH ]"));
        assert!(line.text.len() <= crate::ui::COLUMNS);
    }
}
