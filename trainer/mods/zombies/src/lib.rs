//! Zombies, a mod for Julia's Trainer Mod Loader by edupode: https://github.com/edupode/Xbox-game-trainer
//! The city's ambient people are zombies that hear the player; cars break down on the roads; the sky stays dark.
//! See README.md for the design. Runs on the game's own thread (the kit's shared hook).

pub mod natives;
pub mod rules;

use std::collections::{HashMap, HashSet};
use std::sync::Mutex;

use natives as n;
use rules::{ALWAYS_FIGHT, Config, FIGHT_ARMED_WHEN_UNARMED, Player, alerted, car_damage, gives_up, noise_radius};
use vi_mod_kit::vi_game::native::{Native, fcell};
use vi_mod_kit::vi_game::{site, world};
use vi_mod_kit::{Ctx, ModInfo, declare_mod};

declare_mod!(ModInfo { id: "zombies", version: env!("CARGO_PKG_VERSION"), start, tick });

const PEOPLE_RADIUS: f32 = 120.0;
const CAR_RADIUS: f32 = 150.0;
const MOST: usize = 48;
const SCAN_MS: u64 = 250;
const CARS_PER_SCAN: usize = 3;
struct State {
    cfg: Config,
    good: HashSet<&'static str>,
    world: bool,
    weather: bool,
    /// The zombies being watched (by ped address and entity id): its handle, and whether it is alerted.
    zombies: HashMap<(usize, u32), ([u64; 2], bool)>,
    /// Everyone already turned once (cleared when it grows too big).
    turned: HashSet<(usize, u32)>,
    cars: HashSet<(usize, u32)>,
    next_scan: u64,
    next_weather: u64,
    next_blackout: u64,
    counts: (u32, u32, u32),
    next_report: u64,
}

static STATE: Mutex<Option<State>> = Mutex::new(None);

impl State {
    fn can(&self, n: &Native) -> bool {
        self.good.contains(n.name)
    }
    fn call(&self, base: usize, n: &Native, args: &mut [u64]) {
        if self.can(n) {
            n.call(base, args);
        }
    }
    fn yes(&self, base: usize, n: &Native, args: &mut [u64]) -> bool {
        self.can(n) && n.call_ret(base, args, 1)[0] & 1 != 0
    }
    fn float(&self, base: usize, n: &Native, args: &mut [u64]) -> f32 {
        if self.can(n) { f32::from_bits(n.call_ret(base, args, 1)[0] as u32) } else { 0.0 }
    }
}

fn start(ctx: &Ctx) {
    let cfg = Config::from_ini(&ctx.ini);
    let base = ctx.base;
    let broken_world = world::broken(base);
    let good: HashSet<&'static str> = n::ALL.iter().filter(|x| x.ok(base)).map(|x| x.name).collect();
    let bad: Vec<&str> = n::ALL.iter().filter(|x| !good.contains(x.name)).map(|x| x.name).collect();
    let weather = world::WEATHER_SITES.iter().all(|s| site::matches(base, s));
    ctx.log(&format!("settings: {cfg:?}"));
    if !broken_world.is_empty() {
        ctx.log(&format!("these game functions differ from 1.0.2.1, so people and cars are left alone: {broken_world:?}"));
    }
    if !bad.is_empty() {
        ctx.log(&format!("natives left out (their handler is not the table's): {bad:?}"));
    }
    if !weather {
        ctx.log("the weather functions differ from 1.0.2.1: the weather is left alone");
    }
    let s = State {
        cfg,
        good,
        world: broken_world.is_empty(),
        weather,
        zombies: HashMap::new(),
        turned: HashSet::new(),
        cars: HashSet::new(),
        next_scan: 0,
        next_weather: 0,
        next_blackout: 0,
        counts: (0, 0, 0),
        next_report: 60_000,
    };
    *STATE.lock().unwrap_or_else(|e| e.into_inner()) = Some(s);
    ctx.log("waiting for a player");
}

fn start_effects(s: &State, base: usize) {
    if let Some(name) = s.cfg.timecycle.clone() {
        s.call(base, &n::SET_TRANSITION_TIMECYCLE_MODIFIER, &mut [u64::from(world::joaat(&name)), fcell(5.0)]);
        s.call(base, &n::SET_TIMECYCLE_MODIFIER_STRENGTH, &mut [fcell(s.cfg.timecycle_strength)]);
    }
}

fn tick(ctx: &Ctx, now: u64) {
    let mut guard = STATE.lock().unwrap_or_else(|e| e.into_inner());
    let Some(s) = guard.as_mut() else { return };
    let base = ctx.base;
    if !s.world {
        return;
    }
    let Some(me) = world::player(base).filter(|&p| world::position(p).is_some()) else {
        s.zombies.clear();
        s.turned.clear();
        s.cars.clear();
        s.next_scan = 0;
        return;
    };
    if s.next_scan == 0 {
        start_effects(s, base);
        ctx.log("zombies are loose");
    }
    // Every frame: thin new traffic, and keep the zombies to a shamble.
    s.call(base, &n::VEHICLE_DENSITY, &mut [fcell(s.cfg.traffic)]);
    s.call(base, &n::RANDOM_VEHICLE_DENSITY, &mut [fcell(s.cfg.traffic)]);
    let shamble = fcell(s.cfg.shamble);
    for (&(ped, id), (h, angry)) in &s.zombies {
        if !angry && world::entity_id(ped) == id {
            s.call(base, &n::SET_PED_MOVE_RATE_OVERRIDE, &mut [h[0], h[1], shamble]);
        }
    }
    if s.weather && now >= s.next_weather {
        s.next_weather = now + 30_000;
        if let Some(w) = &s.cfg.weather
            && !world::hold_weather(base, world::joaat(w))
        {
            ctx.log(&format!("the game has no weather called {w}: left alone"));
            s.weather = false;
        }
    }
    if s.cfg.blackout && now >= s.next_blackout {
        s.next_blackout = now + 5_000;
        s.call(base, &n::DISABLE_FAR_ARTIFICIAL_LIGHTS, &mut [1]);
    }
    if now < s.next_scan {
        return;
    }
    s.next_scan = now + SCAN_MS;
    scan(s, base, me);
    if now >= s.next_report {
        s.next_report = now + 60_000;
        let (t, a, c) = s.counts;
        ctx.log(&format!("so far: {t} people turned, {a} times a zombie heard the player, {c} cars broken"));
    }
}

fn scan(s: &mut State, base: usize, me: usize) {
    let (Some(at), Some(mh)) = (world::position(me), world::handle(base, me)) else { return };
    let p = Player {
        speed: s.float(base, &n::GET_ENTITY_SPEED, &mut [mh[0], mh[1]]),
        running: s.yes(base, &n::IS_PED_RUNNING, &mut [mh[0], mh[1]]),
        sprinting: s.yes(base, &n::IS_PED_SPRINTING, &mut [mh[0], mh[1]]),
        shooting: s.yes(base, &n::IS_PED_SHOOTING, &mut [mh[0], mh[1]]),
        in_vehicle: s.yes(base, &n::IS_PED_IN_ANY_VEHICLE, &mut [mh[0], mh[1], 0, 0, 0]),
        horn: s.cfg.horn_input.as_ref().is_some_and(|i| s.yes(base, &n::IS_CONTROL_PRESSED, &mut [0, u64::from(world::joaat(i))])),
    };
    let noise = noise_radius(&p, &s.cfg);

    // The nearest people.
    let mut near: Vec<(usize, f32)> = world::peds(base)
        .into_iter()
        .filter(|&e| e != me)
        .filter_map(|e| world::position(e).map(|q| (e, world::dist2(q, at))))
        .filter(|&(_, d)| d <= PEOPLE_RADIUS * PEOPLE_RADIUS)
        .collect();
    near.sort_by(|a, b| a.1.total_cmp(&b.1));
    near.truncate(MOST);
    let mut seen = HashMap::new();
    for (e, d2) in near {
        if !world::ambient(base, e) {
            continue;
        }
        let key = (e, world::entity_id(e));
        let Some(h) = world::handle(base, e) else { continue };
        if !s.can(&n::IS_PED_DEAD_OR_DYING) || !s.yes(base, &n::IS_PED_HUMAN, &mut [h[0], h[1]]) || s.yes(base, &n::IS_PED_DEAD_OR_DYING, &mut [h[0], h[1], 1]) {
            continue;
        }
        if s.turned.insert(key) {
            turn(s, base, h);
            s.counts.0 += 1;
        }
        let d = d2.sqrt();
        let mut angry = s.zombies.get(&key).is_some_and(|z| z.1);
        if !angry && alerted(d, noise, &s.cfg) {
            fight(s, base, h, mh);
            angry = true;
            s.counts.1 += 1;
        } else if angry && gives_up(d) {
            s.call(base, &n::TASK_WANDER_STANDARD, &mut [h[0], h[1], fcell(10.0), 10]);
            angry = false;
        }
        seen.insert(key, (h, angry));
    }
    s.zombies = seen;
    if s.turned.len() > 4096 {
        s.turned.clear();
    }

    if s.cfg.broken_cars {
        let mut budget = CARS_PER_SCAN;
        for v in world::vehicles(base) {
            let key = (v, world::entity_id(v));
            if s.cars.contains(&key) {
                continue;
            }
            let Some(q) = world::position(v) else { continue };
            let d2 = world::dist2(q, at);
            // The car the player is in (or about to take) is never broken.
            if !(36.0..=CAR_RADIUS * CAR_RADIUS).contains(&d2) || !world::ambient(base, v) {
                continue;
            }
            let dmg = car_damage(key.1);
            if dmg.roll as f32 >= s.cfg.broken_share * 100.0 {
                s.cars.insert(key);
                continue;
            }
            let Some(h) = world::handle(base, v) else { continue };
            s.cars.insert(key);
            s.call(base, &n::SET_VEHICLE_ENGINE_ON, &mut [h[0], h[1], 0, 1, 1]);
            s.call(base, &n::SET_VEHICLE_ENGINE_HEALTH, &mut [h[0], h[1], fcell(0.0)]);
            s.call(base, &n::SET_VEHICLE_BODY_HEALTH, &mut [h[0], h[1], fcell(250.0)]);
            s.call(base, &n::SET_VEHICLE_PETROL_TANK_HEALTH, &mut [h[0], h[1], fcell(650.0)]);
            // Engine health already disables the vehicle. The separate undriveable flag hit a crash path on 1.0.2.1.
            s.call(base, &n::SET_VEHICLE_DIRT_LEVEL, &mut [h[0], h[1], fcell(15.0)]);
            for door in &dmg.doors {
                s.call(base, &n::SET_VEHICLE_DOOR_BROKEN, &mut [h[0], h[1], u64::from(*door), 0]);
            }
            s.call(base, &n::SET_VEHICLE_TYRE_BURST, &mut [h[0], h[1], u64::from(dmg.tyre), 1, fcell(1000.0)]);
            s.counts.2 += 1;
            budget -= 1;
            if budget == 0 { break; }
        }
        if s.cars.len() > 4096 {
            s.cars.clear();
        }
    }
}

/// Makes a person a zombie: a drunk shamble, blood, no fear, fighting unarmed when it is alerted.
fn turn(s: &State, base: usize, h: [u64; 2]) {
    s.call(base, &n::SET_PED_DRUNKNESS, &mut [h[0], h[1], 1, fcell(1.0)]);
    for attribute in [ALWAYS_FIGHT, FIGHT_ARMED_WHEN_UNARMED] {
        s.call(base, &n::SET_PED_COMBAT_ATTRIBUTES, &mut [h[0], h[1], attribute, 1]);
    }
    for pack in &s.cfg.blood {
        s.call(base, &n::APPLY_PED_DAMAGE_PACK, &mut [h[0], h[1], u64::from(world::joaat(pack)), fcell(0.0), fcell(1.0)]);
    }
}

/// An alerted zombie goes for the player and keeps at it.
fn fight(s: &State, base: usize, who: [u64; 2], target: [u64; 2]) {
    s.call(base, &n::SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, &mut [who[0], who[1], 1]);
    s.call(base, &n::TASK_COMBAT_PED, &mut [who[0], who[1], target[0], target[1], 0, 16, 0, 0]);
    s.call(base, &n::SET_PED_KEEP_TASK, &mut [who[0], who[1], 1]);
}
