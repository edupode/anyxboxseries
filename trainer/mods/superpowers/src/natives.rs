//! The natives the superpowers mod calls (the ScriptHook VI table for the 1.0.2.1 exe; checked at start).

use vi_mod_kit::vi_game::native::Native;

pub const GET_GAMEPLAY_CAM_ROT: Native = Native { name: "GET_GAMEPLAY_CAM_ROT", rva: 0x03CD_1FC0, hash: 0xA7D6_A859_FDAD_2D4A };
pub const SHOOT_SINGLE_BULLET_BETWEEN_COORDS: Native =
    Native { name: "SHOOT_SINGLE_BULLET_BETWEEN_COORDS", rva: 0x03E8_44A0, hash: 0x389F_90D3_7989_AB34 };
pub const ADD_EXPLOSION: Native = Native { name: "ADD_EXPLOSION", rva: 0x03C0_4930, hash: 0x6256_DACF_8290_A709 };
pub const SET_ENTITY_VELOCITY: Native = Native { name: "SET_ENTITY_VELOCITY", rva: 0x03C1_4F10, hash: 0x9169_2E90_E366_4484 };
pub const APPLY_FORCE_TO_ENTITY: Native = Native { name: "APPLY_FORCE_TO_ENTITY", rva: 0x03C0_5850, hash: 0xCCC0_F63B_0EA1_70A2 };
pub const SET_ENTITY_INVINCIBLE: Native = Native { name: "SET_ENTITY_INVINCIBLE", rva: 0x03C1_4370, hash: 0x3BD9_0347_5A3C_78C9 };
pub const SET_PED_CAN_RAGDOLL: Native = Native { name: "SET_PED_CAN_RAGDOLL", rva: 0x04BD_83B0, hash: 0xA95A_B1D5_4ED7_C88F };
pub const SET_ENTITY_HAS_GRAVITY: Native = Native { name: "SET_ENTITY_HAS_GRAVITY", rva: 0x03C1_3B20, hash: 0x5EF7_C058_F312_48D7 };
pub const IS_PED_IN_ANY_VEHICLE: Native = Native { name: "IS_PED_IN_ANY_VEHICLE", rva: 0x04BF_5E90, hash: 0xE2DA_35F4_6685_4298 };

pub const ALL: &[Native] = &[
    GET_GAMEPLAY_CAM_ROT,
    SHOOT_SINGLE_BULLET_BETWEEN_COORDS,
    ADD_EXPLOSION,
    SET_ENTITY_VELOCITY,
    APPLY_FORCE_TO_ENTITY,
    SET_ENTITY_INVINCIBLE,
    SET_PED_CAN_RAGDOLL,
    SET_ENTITY_HAS_GRAVITY,
    IS_PED_IN_ANY_VEHICLE,
];
