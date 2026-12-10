//! Low Gravity, a mod for Julia's Trainer Mod Loader by edupode (@edupode): https://github.com/edupode/Xbox-game-trainer
//! The whole world falls slowly, on and off with a key. After the moon gravity script mods of GTA V; the code is
//! written for GTA VI.

pub mod natives;

use std::sync::Mutex;

use natives as n;
use vi_mod_kit::keys::{Edge, from_ini, held};
use vi_mod_kit::natives::Checked;
use vi_mod_kit::{Ctx, ModInfo, declare_mod};

declare_mod!(ModInfo { id: "low-gravity", version: env!("CARGO_PKG_VERSION"), start, tick });

/// The game's gravity level for a name of the ini: `moon` (1), `low` (2), `none` (3); anything else is moon.
pub fn level(name: &str) -> u64 {
    match name.to_ascii_lowercase().as_str() {
        "low" => 2,
        "none" => 3,
        _ => 1,
    }
}

struct State {
    key: u16,
    level: u64,
    on: bool,
    press: Edge,
    n: Checked,
}

static STATE: Mutex<Option<State>> = Mutex::new(None);

fn start(ctx: &Ctx) {
    let n = Checked::check(ctx.base, n::ALL);
    if !n.can(&n::SET_GRAVITY_LEVEL) {
        ctx.log("SET_GRAVITY_LEVEL differs from 1.0.2.1: low gravity stays off");
        return;
    }
    let key = from_ini(&ctx.ini, "key", 0x4C);
    let level = level(ctx.ini.get_str("level", "moon"));
    let on = ctx.ini.get_bool("start_on", false);
    if on {
        n.call(&n::SET_GRAVITY_LEVEL, &mut [level]);
    }
    *STATE.lock().unwrap_or_else(|e| e.into_inner()) = Some(State { key, level, on, press: Edge::default(), n });
    ctx.log(&format!("low gravity ready (level {level}, on: {on})"));
}

fn tick(ctx: &Ctx, _now: u64) {
    let mut guard = STATE.lock().unwrap_or_else(|e| e.into_inner());
    let Some(s) = guard.as_mut() else { return };
    if s.press.pressed(held(s.key)) {
        s.on = !s.on;
        s.n.call(&n::SET_GRAVITY_LEVEL, &mut [if s.on { s.level } else { 0 }]);
        ctx.log(if s.on { "low gravity on" } else { "normal gravity" });
    }
}
