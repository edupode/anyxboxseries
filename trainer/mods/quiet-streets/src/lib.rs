use std::sync::Mutex;
use vi_mod_kit::keys::{Edge, from_ini, held};
use vi_mod_kit::natives::Checked;
use vi_mod_kit::vi_game::{
    native::{Native, fcell},
    world,
};
use vi_mod_kit::{Ctx, ModInfo, declare_mod};

declare_mod!(ModInfo {
    id: "quiet-streets",
    version: env!("CARGO_PKG_VERSION"),
    start,
    tick
});

const AMBIENT_PED_DENSITY: Native = Native {
    name: "_SET_AMBIENT_PED_DENSITY_MULTIPLIER_THIS_FRAME",
    rva: 0x04BD_BD40,
    hash: 0x1DF5_91DA_54F2_AAC0,
};
const SCENARIO_PED_DENSITY: Native = Native {
    name: "SET_SCENARIO_PED_DENSITY_MULTIPLIER_THIS_FRAME",
    rva: 0x04BD_B5E0,
    hash: 0x5E3F_C767_85AA_9EBC,
};
const VEHICLE_DENSITY: Native = Native {
    name: "SET_VEHICLE_DENSITY_MULTIPLIER_THIS_FRAME",
    rva: 0x04A9_2990,
    hash: 0x03D8_4ECC_9F9C_8B14,
};
const RANDOM_VEHICLE_DENSITY: Native = Native {
    name: "SET_RANDOM_VEHICLE_DENSITY_MULTIPLIER_THIS_FRAME",
    rva: 0x04A9_0FD0,
    hash: 0x6F1E_15F3_E06E_2BBB,
};
const PARKED_VEHICLE_DENSITY: Native = Native {
    name: "SET_PARKED_VEHICLE_DENSITY_MULTIPLIER_THIS_FRAME",
    rva: 0x04A9_08C0,
    hash: 0xC729_E2B5_0120_5689,
};
const ALL: &[Native] = &[
    AMBIENT_PED_DENSITY,
    SCENARIO_PED_DENSITY,
    VEHICLE_DENSITY,
    RANDOM_VEHICLE_DENSITY,
    PARKED_VEHICLE_DENSITY,
];

struct State {
    key: u16,
    press: Edge,
    n: Checked,
    mode: usize,
}
static STATE: Mutex<Option<State>> = Mutex::new(None);

fn start(ctx: &Ctx) {
    let n = Checked::check(ctx.base, ALL);
    if !n.missing(ALL).is_empty() || !world::broken(ctx.base).is_empty() {
        ctx.log("Unsupported game build. Mod disabled.");
        return;
    }
    let key = from_ini(&ctx.ini, "key", u16::from(b'J'));
    *STATE.lock().unwrap_or_else(|e| e.into_inner()) = Some(State {
        key,
        press: Edge::default(),
        n,
        mode: 0,
    });
}
fn tick(ctx: &Ctx, _now: u64) {
    let mut guard = STATE.lock().unwrap_or_else(|e| e.into_inner());
    let Some(s) = guard.as_mut() else { return };
    let pressed = s.press.pressed(held(0x12) && held(s.key));

    if pressed {
        s.mode = (s.mode + 1) % MODES.len();
        ctx.log(MODES[s.mode].0);
    }
    if s.mode == 0 || world::player(ctx.base).is_none() {
        return;
    }
    let (_, traffic, people) = MODES[s.mode];
    if traffic < 1.0 {
        for native in [
            VEHICLE_DENSITY,
            RANDOM_VEHICLE_DENSITY,
            PARKED_VEHICLE_DENSITY,
        ] {
            s.n.call(&native, &mut [fcell(traffic)]);
        }
    }
    if people < 1.0 {
        for native in [AMBIENT_PED_DENSITY, SCENARIO_PED_DENSITY] {
            s.n.call(&native, &mut [fcell(people)]);
        }
    }
}
const MODES: [(&str, f32, f32); 5] = [
    ("Normal", 1.0, 1.0),
    ("Light traffic", 0.25, 1.0),
    ("Empty roads", 0.0, 1.0),
    ("No pedestrians", 1.0, 0.0),
    ("Quiet streets", 0.0, 0.0),
];

#[test]
fn independent_controls_and_default() {
    assert_eq!(MODES[0], ("Normal", 1.0, 1.0));
    for car in [0.0, 1.0] {
        for ped in [0.0, 1.0] {
            assert!(MODES.iter().any(|&(_, a, b)| a == car && b == ped));
        }
    }
}
