//! Julia's Trainer Mod Loader, by edupode: the kit's checked natives (no game needed).

use vi_mod_kit::natives::{Checked, from_cells};
use vi_mod_kit::vi_game::native::{Native, vcells};

const A: Native = Native { name: "A", rva: 0x1000, hash: 1 };
const B: Native = Native { name: "B", rva: 0x2000, hash: 2 };

#[test]
fn only_checked_natives_can_be_called() {
    let n = Checked::with(0, &["A"]);
    assert!(n.can(&A));
    assert!(!n.can(&B));
    assert_eq!(n.missing(&[A, B]), vec!["B"]);
}

#[test]
fn a_native_that_failed_its_check_is_never_called() {
    // Base 0: calling B for real would fault, so these prove nothing is called.
    let n = Checked::with(0, &[]);
    n.call(&B, &mut [1, 2]);
    assert!(!n.yes(&B, &mut []));
    assert_eq!(n.float(&B, &mut []), 0.0);
    assert_eq!(n.vec(&B, &mut []), None);
}

#[test]
fn a_vector_reads_back_from_two_cells() {
    let v = [1.5, -2.0, 300.25];
    assert_eq!(from_cells(vcells(v)), v);
}
