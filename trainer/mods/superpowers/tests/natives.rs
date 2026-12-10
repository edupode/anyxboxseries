//! Julia's Trainer Mod Loader, by edupode: the superpowers mod's native list is checked at start, by name.

use std::collections::HashSet;
use superpowers::natives::ALL;

#[test]
fn every_native_is_listed_once() {
    let names: HashSet<_> = ALL.iter().map(|n| n.name).collect();
    let rvas: HashSet<_> = ALL.iter().map(|n| n.rva).collect();
    let hashes: HashSet<_> = ALL.iter().map(|n| n.hash).collect();
    assert_eq!(names.len(), ALL.len());
    assert_eq!(rvas.len(), ALL.len());
    assert_eq!(hashes.len(), ALL.len());
    assert!(ALL.iter().all(|n| n.rva > 0x0100_0000 && n.hash != 0));
}
