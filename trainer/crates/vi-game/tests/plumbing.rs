//! Julia's Trainer Mod Loader, by edupode: the checks of the game plumbing shared by the trainer and the mods.

use std::ffi::c_void;
use std::sync::atomic::{AtomicUsize, Ordering};

use vi_game::{hook, native, site, thread};

#[test]
fn stub_saves_registers_calls_runs_the_original_and_jumps_back() {
    let original = [0x56, 0x57, 0x53, 0x48, 0x83, 0xec, 0x30];
    let c = hook::stub_code(0x1122_3344_5566_7788, &original, 0xAABB_CCDD_EEFF_0011);
    assert_eq!(&c[..12], &[0x51, 0x52, 0x41, 0x50, 0x41, 0x51, 0x41, 0x52, 0x41, 0x53, 0x50, 0x48]);
    assert!(c.windows(8).any(|w| w == 0x1122_3344_5566_7788u64.to_le_bytes()));
    let tail = &c[c.len() - 14..];
    assert_eq!(&tail[..6], &[0xFF, 0x25, 0, 0, 0, 0]);
    assert_eq!(&tail[6..], &0xAABB_CCDD_EEFF_0011u64.to_le_bytes());
    let at = c.len() - 14 - original.len();
    assert_eq!(&c[at..at + original.len()], &original);
}

#[test]
fn a_site_matches_its_bytes_and_not_one_byte_off() {
    static BUF: [u8; 8] = [0, 0, 0xAA, 0xBB, 0xCC, 0, 0, 0];
    let base = BUF.as_ptr() as usize;
    assert!(site::matches(base, &site::Site { name: "t", rva: 2, bytes: &[0xAA, 0xBB, 0xCC] }));
    assert!(!site::matches(base, &site::Site { name: "t", rva: 2, bytes: &[0xAA, 0xBB, 0xCD] }));
}

#[test]
fn cells_hold_floats_and_vectors_as_the_game_reads_them() {
    assert_eq!(native::fcell(1.0), 0x3F80_0000);
    assert_eq!(native::vcells([1.0, 2.0, 3.0]), [0x4000_0000_3F80_0000, 0x4040_0000]);
}

#[test]
fn a_handler_is_known_by_its_argument_check_and_its_hash() {
    let hash = 0xF845_3B7B_0E99_1B7Bu64;
    let mut code = vec![0x90u8; 0x100];
    code[4..8].copy_from_slice(&[0x83, 0x79, 0x10, 0x00]);
    code[40] = 0x48;
    code[41] = 0xB9;
    code[42..50].copy_from_slice(&hash.to_le_bytes());
    let base = code.as_ptr() as usize;
    assert!(native::handler_ok(base, 0, hash));
    assert!(!native::handler_ok(base, 0, hash ^ 1));
}

#[test]
fn the_game_thread_head_is_the_original_or_a_jump_left_by_a_hook() {
    let s = &thread::GAME_THREAD_SITE;
    assert!(thread::head_ok(s.bytes));
    let mut hooked = s.bytes.to_vec();
    hooked[..7].copy_from_slice(&[0xE9, 1, 2, 3, 4, 0x90, 0x90]);
    assert!(thread::head_ok(&hooked));
    hooked[7] ^= 0xFF;
    assert!(!thread::head_ok(&hooked));
    let mut other = s.bytes.to_vec();
    other[0] = 0xCC;
    assert!(!thread::head_ok(&other));
}

#[test]
fn the_mapping_is_named_by_process() {
    assert_eq!(thread::mapping_name(1234), "Local\\JuliasTrainerModLoader-GameThread-1234");
}

static ORDER: AtomicUsize = AtomicUsize::new(0);
extern "C" fn first(_: *mut c_void) {
    let _ = ORDER.compare_exchange(0, 1, Ordering::SeqCst, Ordering::SeqCst);
}
extern "C" fn second(_: *mut c_void) {
    let _ = ORDER.compare_exchange(1, 2, Ordering::SeqCst, Ordering::SeqCst);
}

#[test]
fn the_registry_runs_callbacks_in_the_order_they_came() {
    let mut r = thread::Registry::default();
    r.add(first, std::ptr::null_mut());
    r.add(second, std::ptr::null_mut());
    assert_eq!(r.len(), 2);
    r.run_all();
    assert_eq!(ORDER.load(Ordering::SeqCst), 2);
}

extern "C" fn nothing(_: *mut c_void) {}

#[test]
fn the_first_module_hooks_and_the_next_one_joins() {
    // A copy of the game function's first bytes in executable memory: it is hooked, never run.
    let s = &thread::GAME_THREAD_SITE;
    let base = hook::alloc_near(0x7FF0_0000_0000, 4096).expect("a page");
    // SAFETY: a fresh page of 4096 bytes, more than the site.
    unsafe { std::ptr::copy_nonoverlapping(s.bytes.as_ptr(), base as *mut u8, s.bytes.len()) };
    let fake = site::Site { name: s.name, rva: 0, bytes: s.bytes };
    let a = thread::attach_at(base, &fake, nothing, std::ptr::null_mut()).expect("first attach");
    assert_eq!(a, thread::Attach::Installed);
    let mut head = [0u8; 23];
    assert!(vi_game::mem::read(base, &mut head));
    assert_eq!(head[0], 0xE9);
    assert!(thread::head_ok(&head));
    let b = thread::attach_at(base, &fake, nothing, std::ptr::null_mut()).expect("second attach");
    assert_eq!(b, thread::Attach::Joined);
    assert_eq!(thread::registered(), 2);
}

#[test]
fn a_handler_that_saves_xmm_registers_first_still_passes() {
    // APPLY_PED_DAMAGE_PACK: push rsi; sub rsp,50h; two vmovaps saves; then cmp dword [rcx+10h],0 at byte 17.
    let hash = 0x7734_F6C0_B920_6E78u64;
    let mut code = vec![0xCCu8; 0x100];
    code[..21].copy_from_slice(&[
        0x56, 0x48, 0x83, 0xec, 0x50, 0xc5, 0xf8, 0x29, 0x7c, 0x24, 0x40, 0xc5, 0xf8, 0x29, 0x74, 0x24, 0x30, 0x83, 0x79, 0x10, 0x00,
    ]);
    code[140..142].copy_from_slice(&[0x48, 0xB9]);
    code[142..150].copy_from_slice(&hash.to_le_bytes());
    assert!(native::handler_ok(code.as_ptr() as usize, 0, hash));
}
