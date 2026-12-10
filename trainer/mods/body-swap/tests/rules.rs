//! Julia's Trainer Mod Loader, by edupode: body swap waits for a model to load, then gives up.

use body_swap::Pending;

#[test]
fn a_swap_waits_for_its_model_then_gives_up_after_five_seconds() {
    let p = Pending { model: 7, since: 1_000 };
    assert!(!p.expired(5_999));
    assert!(p.expired(6_001));
}
