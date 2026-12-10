//! Example, the smallest mod for Julia's Trainer Mod Loader (by edupode, @edupode): copy this folder to start yours.
//! F5 (or the key in example.ini) writes where the player stands to the mod's log; `big_jump = on` throws the player
//! up instead. See docs/MODDING.md.

use std::sync::Mutex;

use vi_mod_kit::keys::{Edge, held, vk_from_name};
use vi_mod_kit::natives::Checked;
use vi_mod_kit::vi_game::native::{Native, vcells};
use vi_mod_kit::vi_game::world;
use vi_mod_kit::{Ctx, ModInfo, declare_mod};

// 1. Declare the mod: its catalog id, its version, and the two functions the kit calls on the game thread.
declare_mod!(ModInfo { id: "example", version: env!("CARGO_PKG_VERSION"), start, tick });

// 2. Every native the mod calls: its name, its address in the 1.0.2.1 exe (rva) and its hash. The kit checks each
//    one against the running exe and never calls one that does not match.
const SET_ENTITY_VELOCITY: Native = Native { name: "SET_ENTITY_VELOCITY", rva: 0x03C1_4F10, hash: 0x9169_2E90_E366_4484 };
const ALL: &[Native] = &[SET_ENTITY_VELOCITY];

struct State {
    key: u16,
    big_jump: bool,
    press: Edge,
    n: Checked,
}

static STATE: Mutex<Option<State>> = Mutex::new(None);

// 3. Once, when the game is found: read the ini (example.ini beside example.dll), check the natives, log.
fn start(ctx: &Ctx) {
    let key = vk_from_name(ctx.ini.get_str("key", "F5")).unwrap_or(0x74);
    let big_jump = ctx.ini.get_bool("big_jump", false);
    let n = Checked::check(ctx.base, ALL);
    let missing = n.missing(ALL);
    if !missing.is_empty() {
        ctx.log(&format!("natives that do not match this exe, left out: {missing:?}"));
    }
    *STATE.lock().unwrap_or_else(|e| e.into_inner()) = Some(State { key, big_jump, press: Edge::default(), n });
    ctx.log("example ready: press the key in the game");
}

// 4. Every frame: `now` is the milliseconds since the mod started. Keep it quick: the game waits for it.
fn tick(ctx: &Ctx, _now: u64) {
    let mut guard = STATE.lock().unwrap_or_else(|e| e.into_inner());
    let Some(s) = guard.as_mut() else { return };
    if !s.press.pressed(held(s.key)) {
        return;
    }
    let Some(me) = world::player(ctx.base) else { return };
    let Some(p) = world::position(me) else { return };
    ctx.log(&format!("the player is at x {:.1}, y {:.1}, z {:.1}", p[0], p[1], p[2]));
    if s.big_jump
        && let Some(h) = world::handle(ctx.base, me)
    {
        let v = vcells([0.0, 0.0, 15.0]);
        s.n.call(&SET_ENTITY_VELOCITY, &mut [h[0], h[1], v[0], v[1]]);
    }
}
