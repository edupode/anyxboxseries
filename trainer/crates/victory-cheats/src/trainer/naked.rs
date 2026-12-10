//! 18+: nudity, for adult players only. Takes the clothes off the player and, if asked, off the adult people around.
//!
//! The way it does it follows Open Menyoo (MystifiedSky, GPL-3.0, after Menyoo DX12 v3.1.8 by joeplenty, MIT): read the
//! ped's appearance (its MetaPed data), keep every body part, and remove every clothing category in one call to the
//! game's own remover. The function addresses are Menyoo DX12 v3.1.8's, each checked here against the bytes it starts
//! with in 1.0.2.1.
//!
//! Never children: a person is undressed only when their model is one of [`super::adults::ADULT_MODELS`] (models the
//! game names as adults) or they are one of the two protagonists. Anyone else stays dressed, whatever the game says.

use std::collections::HashSet;
use std::sync::Mutex;

use super::{Site, Toggle, available, base, entity_id, is_on, model_of, note, people_around, rd_u32, rd_u64};

pub(super) const GET_PED_METAPED_DATA: Site = Site { name: "GET_PED_METAPED_DATA", rva: 0x00FE_83B0, bytes: &[0x89, 0xC8, 0x25, 0x00, 0x00, 0x3E, 0x00, 0x3D, 0x00, 0x00, 0x06, 0x00, 0x75, 0x34, 0x81, 0xE1] };
pub(super) const IS_BASE_BODY_CAT: Site = Site { name: "IS_BASE_BODY_CAT", rva: 0x011D_6060, bytes: &[0x56, 0x0F, 0xB7, 0x15, 0x98, 0x07, 0x98, 0x09, 0x48, 0x85, 0xD2, 0x74, 0x4F, 0x4C, 0x8B, 0x05] };
pub(super) const METAPED_REMOVE_CATEGORIES: Site = Site { name: "METAPED_REMOVE_CATEGORIES", rva: 0x027A_B720, bytes: &[0x41, 0x56, 0x56, 0x57, 0x55, 0x53, 0x48, 0x83, 0xEC, 0x30, 0x48, 0x85, 0xC9, 0x74, 0x48, 0x83] };
pub(super) const IS_PED_PROTAG_MALE: Site = Site { name: "IS_PED_PROTAG_MALE", rva: 0x04B3_1A90, bytes: &[0x56, 0x48, 0x83, 0xEC, 0x20, 0x48, 0x85, 0xC9, 0x74, 0x43, 0x48, 0x89, 0xCE, 0x8B, 0x89, 0x9C] };
pub(super) const IS_PED_PROTAG_FEMALE: Site = Site { name: "IS_PED_PROTAG_FEMALE", rva: 0x04B3_1AF0, bytes: &[0x56, 0x48, 0x83, 0xEC, 0x20, 0x48, 0x85, 0xC9, 0x74, 0x43, 0x48, 0x89, 0xCE, 0x8B, 0x89, 0x9C] };
pub(super) const IS_PED_DEAD: Site = Site { name: "IS_PED_DEAD", rva: 0x04E3_FA30, bytes: &[0x56, 0x48, 0x83, 0xEC, 0x20, 0xE8, 0x46, 0x81, 0xF7, 0xFF, 0x48, 0x85, 0xC0, 0x75, 0x0E, 0x48] };
pub(super) const GET_METAPED_TYPE: Site = Site { name: "GET_METAPED_TYPE", rva: 0x0279_9490, bytes: &[0x56, 0x48, 0x83, 0xEC, 0x20, 0x31, 0xD2, 0x45, 0x31, 0xC0, 0x31, 0xF6, 0xE8, 0x6F, 0x63, 0x92] };

/// What undressing needs (also in [`super::SITES`], so a different game build turns it off).
pub(super) const NEEDS: &[Site] =
    &[GET_PED_METAPED_DATA, IS_BASE_BODY_CAT, METAPED_REMOVE_CATEGORIES, IS_PED_PROTAG_MALE, IS_PED_PROTAG_FEMALE, IS_PED_DEAD, GET_METAPED_TYPE];

// The body's own categories (Menyoo DX12 v3.1.8's map): never removed.
pub(super) const BODY_UPPERS: u32 = 0x3817_131D;
pub(super) const BODY_LOWERS: u32 = 0x4492_5BFD;
pub(super) const NIPPLES: u32 = 0x560B_FB65;
pub(super) const GENITALS: u32 = 0x2A7A_13A4;
pub(super) const BODY_LOWER_F_DETAIL: u32 = 0xC8BC_4E01;
const BODY: [u32; 5] = [BODY_UPPERS, BODY_LOWERS, NIPPLES, GENITALS, BODY_LOWER_F_DETAIL];

/// How far around the player people are undressed, and how many new ones each half second.
const REACH: f32 = 60.0;
const EACH_TIME: usize = 6;

/// Whether `model` is one the game names as an adult's.
pub(super) fn adult_model(model: u64) -> bool {
    super::adults::ADULT_MODELS.binary_search(&model).is_ok()
}

/// The clothing categories to take off, from the ped's categories (each with whether the game calls it part of the
/// base body): none when the ped lacks a whole body under the clothes (it would be left with holes), unless it is one
/// of the two protagonists, who always have one.
pub(super) fn clothes_to_remove(cats: &[(u32, bool)], protagonist: bool) -> Vec<u32> {
    let has = |c: u32| cats.iter().any(|&(x, _)| x == c);
    if !protagonist && !(has(BODY_UPPERS) && has(BODY_LOWERS)) {
        return Vec::new();
    }
    let mut out = Vec::new();
    for &(c, base_body) in cats {
        if c != 0 && !base_body && !BODY.contains(&c) && !out.contains(&c) {
            out.push(c);
        }
    }
    out
}

/// The peds already undressed (pointer and id, as pointers are reused), forgotten when the switch goes off.
static DONE: Mutex<Option<HashSet<(usize, u32)>>> = Mutex::new(None);
static WARNED: std::sync::atomic::AtomicBool = std::sync::atomic::AtomicBool::new(false);

fn protagonist(ped: usize) -> bool {
    game!(IS_PED_PROTAG_MALE, fn(usize) -> u8)(ped) != 0 || game!(IS_PED_PROTAG_FEMALE, fn(usize) -> u8)(ped) != 0
}

/// The ped's categories, read from its MetaPed data, with whether each is part of its base body.
fn categories(id: u32) -> Option<Vec<(u32, bool)>> {
    let mp = game!(GET_PED_METAPED_DATA, fn(u32) -> u64)(id) as usize;
    if mp <= 0x10000 {
        return None;
    }
    let count = rd_u32(mp + 0x160)?.min(256);
    let is_base = game!(IS_BASE_BODY_CAT, fn(u32) -> u8);
    let mut out = Vec::with_capacity(count as usize);
    for i in 0..count as usize {
        let Some(chunk) = rd_u64(mp + 0x168 + i / 3 * 8).filter(|&c| c > 0x10000) else { continue };
        let Some(asset) = rd_u64(chunk as usize + i % 3 * 0x28).filter(|&a| a > 0x10000) else { continue };
        if let Some(cat) = rd_u32(asset as usize + 0x54).filter(|&c| c != 0) {
            out.push((cat, is_base(cat) != 0));
        }
    }
    Some(out)
}

/// Takes `ped`'s clothes off, if it is an adult (or a protagonist) with a whole body; how many categories went.
fn undress(ped: usize, player: bool) -> usize {
    let id = entity_id(ped);
    if id == 0 || id == 0x1_FFFF {
        return 0;
    }
    let lead = protagonist(ped);
    let model = model_of(ped);
    if !lead && !adult_model(model) {
        return 0;
    }
    if !player && game!(IS_PED_DEAD, fn(u32) -> u8)(id) != 0 {
        return 0;
    }
    // 0 man, 1 woman; anything else (animals, creatures) is left alone.
    if !lead && game!(GET_METAPED_TYPE, fn(u64) -> u8)(model) > 1 {
        return 0;
    }
    let Some(cats) = categories(id) else { return 0 };
    let off = clothes_to_remove(&cats, lead);
    if off.is_empty() {
        return 0;
    }
    #[repr(C)]
    struct Slice {
        ptr: *const u32,
        count: u32,
        pad: u32,
    }
    let slice = Slice { ptr: off.as_ptr(), count: off.len() as u32, pad: 0 };
    // Menyoo's checked signature: (CPed*, *const categories, out removed = null, reason 0x1d).
    game!(METAPED_REMOVE_CATEGORIES, fn(usize, *const Slice, *mut u8, u8))(ped, &slice, std::ptr::null_mut(), 0x1d);
    off.len()
}

/// Each half second, from the game's thread: the player, then up to [`EACH_TIME`] new adults nearby.
pub(super) fn tick(ped: usize) {
    let me = is_on(Toggle::NakedMe) && available(Toggle::NakedMe);
    let all = is_on(Toggle::NakedWorld) && available(Toggle::NakedWorld);
    let Ok(mut done) = DONE.lock() else { return };
    if !all {
        *done = None;
    }
    if !(me || all) {
        WARNED.store(false, std::sync::atomic::Ordering::Relaxed);
        return;
    }
    if !WARNED.swap(true, std::sync::atomic::Ordering::Relaxed) {
        note("18+ nudity: only adults are undressed, never children. Change clothes at a wardrobe to dress again".to_owned());
    }
    if me {
        undress(ped, true);
    }
    if all {
        let done = done.get_or_insert_with(HashSet::new);
        let mut n = 0;
        for p in people_around(ped, REACH, 64) {
            if n == EACH_TIME {
                break;
            }
            if done.insert((p, entity_id(p))) && undress(p, false) > 0 {
                n += 1;
            }
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn only_listed_adult_models_count_as_adults() {
        assert!(super::super::adults::ADULT_MODELS.windows(2).all(|w| w[0] < w[1]), "sorted, each once");
        assert!(adult_model(0x6DB2_72CD_1651_57FA), "a_f_y_aa_localsexy_swim_athletic_mid_00");
        assert!(!adult_model(0), "no model");
        assert!(!adult_model(0x4EB0_B1C3_241D_1C65), "a mission model is not on the list");
    }

    #[test]
    fn clothes_go_and_the_body_stays() {
        let shirt = 0x1111_1111;
        let shoes = 0x2222_2222;
        let cats = [(BODY_UPPERS, false), (BODY_LOWERS, false), (shirt, false), (shoes, false), (shirt, false), (0x3333_3333, true), (GENITALS, false)];
        assert_eq!(clothes_to_remove(&cats, false), vec![shirt, shoes]);
    }

    #[test]
    fn a_body_without_both_halves_is_left_dressed() {
        let cats = [(BODY_UPPERS, false), (0x1111_1111, false)];
        assert!(clothes_to_remove(&cats, false).is_empty(), "no lower body: taking clothes off would leave a hole");
        assert_eq!(clothes_to_remove(&cats, true), vec![0x1111_1111], "the two protagonists always have their whole body");
    }
}
