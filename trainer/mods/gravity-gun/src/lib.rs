//! Gravity Gun, a mod for Julia's Trainer Mod Loader by edupode (@edupode): https://github.com/edupode/Xbox-game-trainer
//! Grab the person or car the camera points at, carry it in front of you, throw it. After the gravity gun script
//! mods of GTA V; the code is written for GTA VI.

pub mod natives;

use std::sync::Mutex;

use natives as n;
use vi_mod_kit::keys::{Edge, from_ini, held};
use vi_mod_kit::natives::Checked;
use vi_mod_kit::space::{cam_dir, in_sight, toward};
use vi_mod_kit::vi_game::native::vcells;
use vi_mod_kit::vi_game::world;
use vi_mod_kit::{Ctx, ModInfo, declare_mod};

declare_mod!(ModInfo { id: "gravity-gun", version: env!("CARGO_PKG_VERSION"), start, tick });

struct State {
    grab_key: u16,
    throw_key: u16,
    range: f32,
    hold: f32,
    throw_speed: f32,
    grab: Edge,
    throw: Edge,
    held: Option<usize>,
    n: Checked,
}

static STATE: Mutex<Option<State>> = Mutex::new(None);

fn start(ctx: &Ctx) {
    let n = Checked::check(ctx.base, n::ALL);
    let missing = n.missing(n::ALL);
    let broken = world::broken(ctx.base);
    if !missing.is_empty() || !broken.is_empty() {
        ctx.log(&format!("the game differs from 1.0.2.1 ({missing:?}, {broken:?}): the gravity gun stays off"));
        return;
    }
    let ini = &ctx.ini;
    let s = State {
        grab_key: from_ini(ini, "grab_key", 0x54),
        throw_key: from_ini(ini, "throw_key", 0x59),
        range: ini.get_f32("range", 60.0).clamp(5.0, 200.0),
        hold: ini.get_f32("hold_distance", 7.0).clamp(3.0, 30.0),
        throw_speed: ini.get_f32("throw_speed", 60.0).clamp(5.0, 200.0),
        grab: Edge::default(),
        throw: Edge::default(),
        held: None,
        n,
    };
    *STATE.lock().unwrap_or_else(|e| e.into_inner()) = Some(s);
    ctx.log("gravity gun ready");
}

fn set_gravity(s: &State, h: [u64; 2], on: bool) {
    s.n.call(&n::SET_ENTITY_HAS_GRAVITY, &mut [h[0], h[1], u64::from(on)]);
}

fn tick(ctx: &Ctx, _now: u64) {
    let mut guard = STATE.lock().unwrap_or_else(|e| e.into_inner());
    let Some(s) = guard.as_mut() else { return };
    let base = ctx.base;
    let Some(me) = world::player(base) else { return };
    let Some(mh) = world::handle(base, me) else { return };
    let grab = s.grab.pressed(held(s.grab_key));
    let throw = s.throw.pressed(held(s.throw_key));
    let Some(cam) = s.n.vec(&n::GET_GAMEPLAY_CAM_COORD, &mut []) else { return };
    let Some(rot) = s.n.vec(&n::GET_GAMEPLAY_CAM_ROT, &mut [2]) else { return };
    let dir = cam_dir(rot);

    // What is held must still be a live ped or car: the game may have removed it.
    if let Some(e) = s.held {
        let alive = world::peds(base).contains(&e) || world::vehicles(base).contains(&e);
        if !alive {
            s.held = None;
        }
    }

    match s.held {
        None if grab => {
            if s.n.yes(&n::IS_PED_IN_ANY_VEHICLE, &mut [mh[0], mh[1], 0, 0, 0]) {
                return;
            }
            let things: Vec<usize> = world::peds(base).into_iter().chain(world::vehicles(base)).filter(|&e| e != me).collect();
            let spots: Vec<[f32; 3]> = things.iter().map(|&e| world::position(e).unwrap_or([f32::MAX; 3])).collect();
            if let Some(i) = in_sight(cam, dir, &spots, s.range, 8.0)
                && let Some(h) = world::handle(base, things[i])
            {
                set_gravity(s, h, false);
                s.held = Some(things[i]);
                ctx.log("grabbed");
            }
        }
        Some(e) => {
            let Some(h) = world::handle(base, e) else { return };
            if grab || throw {
                set_gravity(s, h, true);
                let v = if throw { [dir[0] * s.throw_speed, dir[1] * s.throw_speed, dir[2] * s.throw_speed] } else { [0.0; 3] };
                let c = vcells(v);
                s.n.call(&n::SET_ENTITY_VELOCITY, &mut [h[0], h[1], c[0], c[1]]);
                s.held = None;
                ctx.log(if throw { "thrown" } else { "dropped" });
            } else if let Some(p) = world::position(e) {
                let target = [cam[0] + dir[0] * s.hold, cam[1] + dir[1] * s.hold, cam[2] + dir[2] * s.hold];
                let c = vcells(toward(p, target, 6.0, 40.0));
                s.n.call(&n::SET_ENTITY_VELOCITY, &mut [h[0], h[1], c[0], c[1]]);
            }
        }
        None => {}
    }
}
