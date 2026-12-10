//! Body Swap, a mod for Julia's Trainer Mod Loader by edupode (@edupode): https://github.com/edupode/Xbox-game-trainer
//! Take the look of the person nearest to the player, and go back to the player's own character. After the
//! model changer script mods of GTA V; the code is written for GTA VI (its model names are 64-bit hashes, so the
//! model comes from a person in the world rather than from a list of names).

pub mod natives;

use std::sync::Mutex;

use natives as n;
use vi_mod_kit::keys::{Edge, from_ini, held};
use vi_mod_kit::natives::Checked;
use vi_mod_kit::space::nearest;
use vi_mod_kit::vi_game::world;
use vi_mod_kit::{Ctx, ModInfo, declare_mod};

declare_mod!(ModInfo { id: "body-swap", version: env!("CARGO_PKG_VERSION"), start, tick });

const GIVE_UP_MS: u64 = 5_000;
const REACH: f32 = 30.0;

/// A model being streamed in before the player takes it.
#[derive(Clone, Copy, Debug)]
pub struct Pending {
    pub model: u64,
    pub since: u64,
}

impl Pending {
    pub fn expired(&self, now: u64) -> bool {
        now > self.since + GIVE_UP_MS
    }
}

struct State {
    swap_key: u16,
    back_key: u16,
    swap: Edge,
    back: Edge,
    own: Option<u64>,
    pending: Option<Pending>,
    n: Checked,
}

static STATE: Mutex<Option<State>> = Mutex::new(None);

fn start(ctx: &Ctx) {
    let n = Checked::check(ctx.base, n::ALL);
    let missing = n.missing(n::ALL);
    let broken = world::broken(ctx.base);
    if !missing.is_empty() || !broken.is_empty() {
        ctx.log(&format!("the game differs from 1.0.2.1 ({missing:?}, {broken:?}): body swap stays off"));
        return;
    }
    let s = State {
        swap_key: from_ini(&ctx.ini, "swap_key", 0x75),
        back_key: from_ini(&ctx.ini, "back_key", 0x76),
        swap: Edge::default(),
        back: Edge::default(),
        own: None,
        pending: None,
        n,
    };
    *STATE.lock().unwrap_or_else(|e| e.into_inner()) = Some(s);
    ctx.log("body swap ready");
}

fn model_of(s: &State, h: [u64; 2]) -> Option<u64> {
    s.n.int(&n::GET_ENTITY_MODEL, &mut [h[0], h[1]]).filter(|&m| m != 0)
}

fn tick(ctx: &Ctx, now: u64) {
    let mut guard = STATE.lock().unwrap_or_else(|e| e.into_inner());
    let Some(s) = guard.as_mut() else { return };
    let base = ctx.base;
    let Some(me) = world::player(base) else { return };
    let Some(mh) = world::handle(base, me) else { return };

    if s.swap.pressed(held(s.swap_key)) {
        let Some(pos) = world::position(me) else { return };
        if s.own.is_none() {
            s.own = model_of(s, mh);
        }
        let people: Vec<usize> = world::peds(base)
            .into_iter()
            .filter(|&p| p != me)
            .filter(|&p| world::handle(base, p).is_some_and(|h| s.n.yes(&n::IS_PED_HUMAN, &mut [h[0], h[1]])))
            .collect();
        let spots: Vec<[f32; 3]> = people.iter().map(|&p| world::position(p).unwrap_or([f32::MAX; 3])).collect();
        match nearest(pos, &spots, REACH).and_then(|i| world::handle(base, people[i])).and_then(|h| model_of(s, h)) {
            Some(model) => s.pending = Some(Pending { model, since: now }),
            None => ctx.log("nobody near enough to swap with"),
        }
    }
    if s.back.pressed(held(s.back_key))
        && let Some(model) = s.own
    {
        s.pending = Some(Pending { model, since: now });
    }

    if let Some(p) = s.pending {
        if p.expired(now) {
            s.pending = None;
            ctx.log(&format!("model {:016X} did not load: swap given up", p.model));
            return;
        }
        s.n.call(&n::REQUEST_MODEL, &mut [p.model, 0]);
        if s.n.yes(&n::HAS_MODEL_LOADED, &mut [p.model]) {
            let Some(player) = s.n.int(&n::GET_PLAYER_INDEX, &mut []) else { return };
            s.n.call(&n::SET_PLAYER_MODEL, &mut [player, p.model, 0]);
            s.pending = None;
            ctx.log(&format!("now model {:016X}", p.model));
        }
    }
}
