//! The natives the body-swap mod calls (the ScriptHook VI table for the 1.0.2.1 exe; checked at start).

use vi_mod_kit::vi_game::native::Native;

pub const GET_PLAYER_INDEX: Native = Native { name: "GET_PLAYER_INDEX", rva: 0x04501320, hash: 0x26A8372BB81C7A4F };
pub const GET_ENTITY_MODEL: Native = Native { name: "GET_ENTITY_MODEL", rva: 0x03C0A460, hash: 0x6DEF2C9A2589560C };
pub const IS_PED_HUMAN: Native = Native { name: "IS_PED_HUMAN", rva: 0x04BD0A10, hash: 0x566D8862467FF9E2 };
pub const REQUEST_MODEL: Native = Native { name: "REQUEST_MODEL", rva: 0x04461060, hash: 0x9DB903CF05D701C5 };
pub const HAS_MODEL_LOADED: Native = Native { name: "HAS_MODEL_LOADED", rva: 0x044695E0, hash: 0x622A2E49ED7C4747 };
pub const SET_PLAYER_MODEL: Native = Native { name: "SET_PLAYER_MODEL", rva: 0x044FCDC0, hash: 0x895CEAF912BFC7FF };

pub const ALL: &[Native] = &[GET_PLAYER_INDEX, GET_ENTITY_MODEL, IS_PED_HUMAN, REQUEST_MODEL, HAS_MODEL_LOADED, SET_PLAYER_MODEL];
