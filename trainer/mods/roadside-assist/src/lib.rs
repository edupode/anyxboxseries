use std::sync::Mutex;
use vi_mod_kit::keys::{Edge, from_ini, held};
use vi_mod_kit::natives::Checked;
use vi_mod_kit::vi_game::{
    native::{Native, fcell},
    world,
};
use vi_mod_kit::{Ctx, ModInfo, declare_mod};

declare_mod!(ModInfo {
    id: "roadside-assist",
    version: env!("CARGO_PKG_VERSION"),
    start,
    tick
});

const SET_VEHICLE_FIXED: Native = Native {
    name: "SET_VEHICLE_FIXED",
    rva: 0x04A9_3300,
    hash: 0x562E_51A9_867E_ED7D,
};
const SET_VEHICLE_DIRT_LEVEL: Native = Native {
    name: "SET_VEHICLE_DIRT_LEVEL",
    rva: 0x04A9_2AA0,
    hash: 0x116E_A2F5_8A73_CB9F,
};
const SET_VEHICLE_MUD_LEVEL: Native = Native {
    name: "_SET_VEHICLE_MUD_LEVEL",
    rva: 0x04A9_06D0,
    hash: 0x9B34_CD75_B2EA_1B68,
};
const ALL: &[Native] = &[
    SET_VEHICLE_FIXED,
    SET_VEHICLE_DIRT_LEVEL,
    SET_VEHICLE_MUD_LEVEL,
];

struct State {
    key: u16,
    press: Edge,
    n: Checked,
}
static STATE: Mutex<Option<State>> = Mutex::new(None);

fn start(ctx: &Ctx) {
    let n = Checked::check(ctx.base, ALL);
    if !n.missing(ALL).is_empty() || !world::broken(ctx.base).is_empty() {
        ctx.log("Unsupported game build. Mod disabled.");
        return;
    }
    let key = from_ini(&ctx.ini, "key", u16::from(b'K'));
    *STATE.lock().unwrap_or_else(|e| e.into_inner()) = Some(State {
        key,
        press: Edge::default(),
        n,
    });
}
fn tick(ctx: &Ctx, _now: u64) {
    let mut guard = STATE.lock().unwrap_or_else(|e| e.into_inner());
    let Some(s) = guard.as_mut() else { return };
    let pressed = s.press.pressed(held(0x12) && held(s.key));

    if !pressed {
        return;
    }
    let Some(at) = world::player(ctx.base).and_then(world::position) else {
        return;
    };
    let cars = world::vehicles(ctx.base).into_iter().filter_map(|v| {
        let d = world::dist2(at, world::position(v)?);
        (d <= LIMIT && world::ambient(ctx.base, v)).then_some((v, d))
    });
    let Some(h) = nearest(cars).and_then(|v| world::handle(ctx.base, v)) else {
        ctx.log("No ambient vehicle in range");
        return;
    };
    s.n.call(&SET_VEHICLE_FIXED, &mut [h[0], h[1]]);
    for native in [SET_VEHICLE_DIRT_LEVEL, SET_VEHICLE_MUD_LEVEL] {
        s.n.call(&native, &mut [h[0], h[1], fcell(0.0)]);
    }
    ctx.log("Roadside assist applied");
}

const LIMIT: f32 = 15.0 * 15.0;
fn nearest(cars: impl Iterator<Item = (usize, f32)>) -> Option<usize> {
    cars.filter(|&(_, d)| (0.0..=LIMIT).contains(&d))
        .min_by(|a, b| a.1.total_cmp(&b.1))
        .map(|(v, _)| v)
}
#[test]
fn selects_only_nearest_in_range() {
    assert_eq!(
        nearest([(3, 225.0), (4, 16.0), (5, 30.0)].into_iter()),
        Some(4)
    );
    assert_eq!(nearest([(1, 226.0), (2, f32::NAN)].into_iter()), None);
    assert_eq!(nearest([(1, 225.0)].into_iter()), Some(1));
}
