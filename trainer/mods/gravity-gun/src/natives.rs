//! The natives the gravity-gun mod calls (the ScriptHook VI table for the 1.0.2.1 exe; checked at start).

use vi_mod_kit::vi_game::native::Native;

pub const GET_GAMEPLAY_CAM_ROT: Native = Native { name: "GET_GAMEPLAY_CAM_ROT", rva: 0x03CD1FC0, hash: 0xA7D6A859FDAD2D4A };
pub const GET_GAMEPLAY_CAM_COORD: Native = Native { name: "GET_GAMEPLAY_CAM_COORD", rva: 0x03CD1E40, hash: 0xF467A691A6ACDFDF };
pub const SET_ENTITY_VELOCITY: Native = Native { name: "SET_ENTITY_VELOCITY", rva: 0x03C14F10, hash: 0x91692E90E3664484 };
pub const SET_ENTITY_HAS_GRAVITY: Native = Native { name: "SET_ENTITY_HAS_GRAVITY", rva: 0x03C13B20, hash: 0x5EF7C058F31248D7 };
pub const IS_PED_IN_ANY_VEHICLE: Native = Native { name: "IS_PED_IN_ANY_VEHICLE", rva: 0x04BF5E90, hash: 0xE2DA35F466854298 };

pub const ALL: &[Native] = &[GET_GAMEPLAY_CAM_ROT, GET_GAMEPLAY_CAM_COORD, SET_ENTITY_VELOCITY, SET_ENTITY_HAS_GRAVITY, IS_PED_IN_ANY_VEHICLE];
