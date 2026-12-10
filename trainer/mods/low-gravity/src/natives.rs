//! The natives the low-gravity mod calls (the ScriptHook VI table for the 1.0.2.1 exe; checked at start).

use vi_mod_kit::vi_game::native::Native;

pub const SET_GRAVITY_LEVEL: Native = Native { name: "SET_GRAVITY_LEVEL", rva: 0x03E907E0, hash: 0x469B4D7149A5CD26 };

pub const ALL: &[Native] = &[SET_GRAVITY_LEVEL];
