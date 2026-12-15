//! Superpowers, a mod for Julia's Trainer Mod Loader by edupode (@edupode): https://github.com/edupode/Xbox-game-trainer
//! Flight, an eye laser, a shockwave that throws people and cars, and an invincible player. The idea comes from the
//! superhero script mods of GTA V; the code is written for GTA VI (see README.md). Runs on the game's own thread.

pub mod natives;
pub mod rules;

use std::sync::Mutex;

use natives as n;
use rules::{Config, cam_dir, push, within};
use vi_mod_kit::keys::{Edge, held};
use vi_mod_kit::natives::Checked;
use vi_mod_kit::vi_game::native::{fcell, vcells};
use vi_mod_kit::vi_game::world;
use vi_mod_kit::{Ctx, ModInfo, declare_mod};

declare_mod!(ModInfo { id: "superpowers", version: env!("CARGO_PKG_VERSION"), start, tick });

const VK_W: u16 = 0x57;
const VK_SHIFT: u16 = 0x10;
const LASER_EVERY_MS: u64 = 70;
const KEEP_EVERY_MS: u64 = 1000;

struct State {
    cfg: Config,
    n: Checked,
    weapon: u32,
    flyer: Option<(usize, u32)>,
    next_smash: u64,
    fly: Edge,
    smash: Edge,
    next_laser: u64,
    next_keep: u64,
    counts: (u32, u32),
}

static STATE: Mutex<Option<State>> = Mutex::new(None);

fn start(ctx: &Ctx) {
    let cfg = Config::from_ini(&ctx.ini);
    let n = Checked::check(ctx.base, n::ALL);
    ctx.log(&format!("settings: {cfg:?}"));
    let missing = n.missing(n::ALL);
    if !missing.is_empty() {
        ctx.log(&format!("natives left out (their handler is not the table's): {missing:?}"));
    }
    let broken = world::broken(ctx.base);
    if !broken.is_empty() {
        ctx.log(&format!("these game functions differ from 1.0.2.1, so the powers stay off: {broken:?}"));
        return;
    }
    let weapon = world::joaat(&cfg.laser_weapon);
    *STATE.lock().unwrap_or_else(|e| e.into_inner()) =
        Some(State { cfg, n, weapon, flyer: None, next_smash: 0, fly: Edge::default(), smash: Edge::default(), next_laser: 0, next_keep: 0, counts: (0, 0) });
    ctx.log("superpowers on");
}

fn tick(ctx: &Ctx, now: u64) {
    let mut guard = STATE.lock().unwrap_or_else(|e| e.into_inner());
    let Some(s) = guard.as_mut() else { return };
    let base = ctx.base;
    let Some(me) = world::player(base) else {
        s.flyer = None;
        return;
    };
    let player = (me, world::entity_id(me));
    if s.flyer.is_some_and(|old| old != player) {
        s.flyer = None;
    }
    let (Some(h), Some(pos)) = (world::handle(base, me), world::position(me)) else { return };
    let in_car = !s.n.can(&n::IS_PED_IN_ANY_VEHICLE) || s.n.yes(&n::IS_PED_IN_ANY_VEHICLE, &mut [h[0], h[1], 0, 0, 0]);

    if s.cfg.invincible && now >= s.next_keep {
        s.next_keep = now + KEEP_EVERY_MS;
        s.n.call(&n::SET_ENTITY_INVINCIBLE, &mut [h[0], h[1], 1]);
    }

    let fly = s.fly.pressed(held(s.cfg.fly_key));
    let smash = s.smash.pressed(held(s.cfg.smash_key));
    let laser = held(s.cfg.laser_key) && now >= s.next_laser;
    if s.flyer.is_none() && !fly && !smash && !laser { return; }
    let rotation = s.n.vec(&n::GET_GAMEPLAY_CAM_ROT, &mut [2]).filter(|v| v.iter().all(|x| x.is_finite()));
    let can_fly = !in_car && rotation.is_some() && flight_supported(&s.n);
    let was_flying = s.flyer.is_some();
    let flying = can_fly && (was_flying != fly);
    if flying != was_flying {
        s.flyer = flying.then_some(player);
        s.n.call(&n::SET_ENTITY_HAS_GRAVITY, &mut [h[0], h[1], u64::from(!flying)]);
        s.n.call(&n::SET_PED_CAN_RAGDOLL, &mut [h[0], h[1], u64::from(!flying)]);
        ctx.log(if flying { "flying" } else { "landed" });
    }
    let Some(rot) = rotation else { return };
    let dir = cam_dir(rot);

    if flying {
        let speed = if held(VK_SHIFT) { s.cfg.fly_speed * 2.0 } else { s.cfg.fly_speed };
        let v = if held(VK_W) { dir.map(|x| x * speed) } else { [0.0, 0.0, 0.1] };
        let c = vcells(v);
        s.n.call(&n::SET_ENTITY_VELOCITY, &mut [h[0], h[1], c[0], c[1]]);
    }

    // The eye laser: bullets from just ahead of the eyes along the camera, while its key is held.
    if laser {
        s.next_laser = now + LASER_EVERY_MS;
        let eye = [pos[0] + dir[0] * 1.2, pos[1] + dir[1] * 1.2, pos[2] + 0.65 + dir[2] * 1.2];
        let r = s.cfg.laser_range;
        let end = [eye[0] + dir[0] * r, eye[1] + dir[1] * r, eye[2] + dir[2] * r];
        let (a, b) = (vcells(eye), vcells(end));
        // From, to (two cells each), damage, perfect accuracy, weapon, owner (two cells), audible, visible, speed
        // (-1: the weapon's own).
        s.n.call(
            &n::SHOOT_SINGLE_BULLET_BETWEEN_COORDS,
            &mut [a[0], a[1], b[0], b[1], u64::from(s.cfg.laser_damage), 1, u64::from(s.weapon), h[0], h[1], 1, 0, fcell(-1.0)],
        );
        s.counts.0 += 1;
    }

    // The shockwave: everyone and every car around thrown away from the player, the ground shaken.
    if smash && now >= s.next_smash && !in_car {
        s.next_smash = now + 500;
        let mut hit = 0;
        let targets = world::peds(base).into_iter().chain(world::vehicles(base)).filter(|&e| e != me);
        for e in targets {
            let Some(p) = world::position(e) else { continue };
            if !within(pos, p, s.cfg.smash_radius) || !world::ambient(base, e) {
                continue;
            }
            let Some(eh) = world::handle(base, e) else { continue };
            let f = vcells(push(pos, p, s.cfg.smash_force));
            let zero = vcells([0.0; 3]);
            // Kind 1 (an impulse), the force, no offset, bone 0, world direction, upward pull ignored, scaled by the
            // mass (so a car flies like a person), synced.
            s.n.call(&n::APPLY_FORCE_TO_ENTITY, &mut [eh[0], eh[1], 1, f[0], f[1], zero[0], zero[1], 0, 0, 1, 1, 0, 1]);
            hit += 1;
            if hit >= 24 { break; }
        }
        let at = vcells([pos[0], pos[1], pos[2] - 0.9]);
        // An invisible blast that does no damage: the sound and the shake.
        s.n.call(&n::ADD_EXPLOSION, &mut [at[0], at[1], 0, fcell(0.0), 1, 1, fcell(1.5)]);
        s.counts.1 += 1;
        ctx.log(&format!("shockwave: {hit} thrown"));
    }
}

fn flight_supported(natives: &Checked) -> bool {
    [n::SET_ENTITY_HAS_GRAVITY, n::SET_PED_CAN_RAGDOLL, n::SET_ENTITY_VELOCITY]
        .iter().all(|n| natives.can(n))
}

#[test]
fn no_partial_flight_when_a_required_native_is_missing() {
    let names = [n::SET_ENTITY_HAS_GRAVITY.name, n::SET_PED_CAN_RAGDOLL.name, n::SET_ENTITY_VELOCITY.name];
    assert!(flight_supported(&Checked::with(0, &names)));
    for missing in names {
        let partial: Vec<_> = names.into_iter().filter(|&x| x != missing).collect();
        assert!(!flight_supported(&Checked::with(0, &partial)));
    }
}
