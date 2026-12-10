//! The natives the car-glass mod calls (the ScriptHook VI table for the 1.0.2.1 exe; checked at start).

use vi_mod_kit::vi_game::native::Native;

pub const REMOVE_VEHICLE_WINDOW: Native = Native { name: "REMOVE_VEHICLE_WINDOW", rva: 0x04A8D2D0, hash: 0xEA0D220E8BA0EA5D };

pub const ALL: &[Native] = &[REMOVE_VEHICLE_WINDOW];
