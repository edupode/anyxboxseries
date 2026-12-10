//! Shatter Car Glass, a mod for Julia's Trainer Mod Loader by edupode (@edupode):
//! https://github.com/edupode/Xbox-game-trainer. One key breaks every window of every car around the player.

pub mod natives;

use std::sync::Mutex;

use natives as n;
use vi_mod_kit::keys::{Edge, from_ini, held};
use vi_mod_kit::natives::Checked;
use vi_mod_kit::space::within;
use vi_mod_kit::vi_game::world;
use vi_mod_kit::{Ctx, ModInfo, declare_mod};

declare_mod!(ModInfo { id: "car-glass", version: env!("CARGO_PKG_VERSION"), start, tick });

/// A car's windows, as the game numbers them (front, rear, the two middle ones, windscreens).
const WINDOWS: u64 = 8;

struct State {
    key: u16,
    radius: f32,
    press: Edge,
    n: Checked,
}

static STATE: Mutex<Option<State>> = Mutex::new(None);

fn start(ctx: &Ctx) {
    let n = Checked::check(ctx.base, n::ALL);
    let broken = world::broken(ctx.base);
    if !n.can(&n::REMOVE_VEHICLE_WINDOW) || !broken.is_empty() {
        ctx.log(&format!("the game differs from 1.0.2.1 ({:?}, {broken:?}): the glass stays whole", n.missing(n::ALL)));
        return;
    }
    let key = from_ini(&ctx.ini, "key", 0x42);
    let radius = ctx.ini.get_f32("radius", 25.0).clamp(3.0, 100.0);
    *STATE.lock().unwrap_or_else(|e| e.into_inner()) = Some(State { key, radius, press: Edge::default(), n });
    ctx.log(&format!("car glass ready (radius {radius} m)"));
}

fn tick(ctx: &Ctx, _now: u64) {
    let mut guard = STATE.lock().unwrap_or_else(|e| e.into_inner());
    let Some(s) = guard.as_mut() else { return };
    if !s.press.pressed(held(s.key)) {
        return;
    }
    let base = ctx.base;
    let Some(pos) = world::player(base).and_then(world::position) else { return };
    let mut cars = 0;
    for v in world::vehicles(base) {
        let Some(p) = world::position(v) else { continue };
        if !within(pos, p, s.radius) {
            continue;
        }
        let Some(h) = world::handle(base, v) else { continue };
        for w in 0..WINDOWS {
            s.n.call(&n::REMOVE_VEHICLE_WINDOW, &mut [h[0], h[1], w]);
        }
        cars += 1;
    }
    ctx.log(&format!("glass broken on {cars} cars"));
}
