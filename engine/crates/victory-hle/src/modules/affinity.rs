//! Which of the host's processors the title's threads run on
//! (`VICTORY_TITLE_AFFINITY`).
//!
//! From Darner (VIctory-NVIDIA) by trustno1-coder and its contributors,
//! `darner-hle/src/modules/kernel.rs` at e3dc83a, GPL-3.0-or-later, as this:
//! the `fast`, `free` and `keep` modes, the spread over the slow cores and
//! the measurements quoted below. The console's eight cores are all alike
//! and the title pins its threads by processor number: its busiest workers
//! to 0-7, pools of others to 8-12 and 8-13, one at "time critical" to 13
//! alone. On a processor with two kinds of core those numbers are a mix: on
//! a Core Ultra 9 275HX the fast cores are 0, 1, 10-13, 22 and 23, so six of
//! the title's eight busiest workers were held on slow ones.
#![allow(non_snake_case)]
#![allow(clippy::not_unsafe_ptr_arg_deref)]

use std::ffi::c_void;
use std::sync::OnceLock;

use windows_sys::Win32::System::SystemInformation::GROUP_AFFINITY;

/// How the title's thread affinities are applied.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
enum TitleAffinity {
    /// The title's processor numbers onto the host's fastest cores first;
    /// where all cores are alike nothing changes.
    Fast,
    /// [`Self::Fast`], and a pool of title processors that lands on slow
    /// cores may run on any slow core.
    Spread,
    /// Left to the host's scheduler.
    Free,
    /// As the title asks, number for number.
    Keep,
}

fn mode_of(asked: Option<&str>) -> TitleAffinity {
    match asked.map(str::trim) {
        Some("fast") => TitleAffinity::Fast,
        Some("spread") => TitleAffinity::Spread,
        Some("free") => TitleAffinity::Free,
        _ => TitleAffinity::Keep,
    }
}

fn title_affinity() -> TitleAffinity {
    static MODE: OnceLock<TitleAffinity> = OnceLock::new();
    *MODE.get_or_init(|| mode_of(std::env::var("VICTORY_TITLE_AFFINITY").ok().as_deref()))
}

/// The host's logical processors of group 0, fastest first, and how many are
/// of the fastest kind.
fn fast_first() -> &'static (Vec<u8>, usize) {
    static ORDER: OnceLock<(Vec<u8>, usize)> = OnceLock::new();
    ORDER.get_or_init(|| {
        #[cfg(windows)]
        let cores = victory_gpu::processors();
        #[cfg(not(windows))]
        let cores = Vec::new();
        (order_fast_first(&cores), fastest(&cores))
    })
}

/// Logical processor numbers ordered fastest first (stable by number), from
/// `(number, efficiency class)` pairs.
fn order_fast_first(cores: &[(u8, u8)]) -> Vec<u8> {
    let mut cores = cores.to_vec();
    cores.sort_by(|a, b| b.1.cmp(&a.1).then(a.0.cmp(&b.0)));
    cores.into_iter().map(|c| c.0).collect()
}

/// How many processors are of the fastest kind: all where they are alike.
fn fastest(cores: &[(u8, u8)]) -> usize {
    let top = cores.iter().map(|c| c.1).max();
    cores.iter().filter(|c| Some(c.1) == top).count()
}

/// The title's processor mask with its processor `i` taken as the `i`-th of
/// `order`; bits past `order` stay as they are.
fn remap_mask(mask: usize, order: &[u8]) -> usize {
    (0..usize::BITS as usize)
        .filter(|i| mask & (1 << i) != 0)
        .map(|i| order.get(i).map_or(i, |&p| p as usize))
        .filter(|&to| to < usize::BITS as usize)
        .fold(0, |out, to| out | 1 << to)
}

/// [`remap_mask`], except that a pool of title processors (more than one)
/// past the `fast` first of `order` may run on any processor past them. Five
/// of the title's pooled workers were runnable but put aside 130-145 ms a
/// second each while the slow cores were 27-45 % idle (Darner's kernel
/// trace, Core Ultra 7 265KF, 2026-11-29). A thread pinned to one processor
/// stays on its one core.
fn spread_mask(mask: usize, order: &[u8], fast: usize) -> usize {
    if mask.count_ones() < 2 {
        return remap_mask(mask, order);
    }
    let slow = order.iter().skip(fast).filter(|&&p| u32::from(p) < usize::BITS).fold(0usize, |m, &p| m | 1 << p);
    (0..usize::BITS as usize).filter(|i| mask & (1 << i) != 0).fold(0, |out, i| {
        out | if i >= fast && i < order.len() { slow } else { remap_mask(1 << i, order) }
    })
}

/// [`TitleAffinity`].
pub(super) extern "system" fn SetThreadGroupAffinity(
    thread: *mut c_void,
    affinity: *const GROUP_AFFINITY,
    previous: *mut GROUP_AFFINITY,
) -> i32 {
    use windows_sys::Win32::System::Threading::{GetThreadGroupAffinity, SetThreadGroupAffinity as host_set};
    let mode = title_affinity();
    if affinity.is_null() {
        // SAFETY: the title's arguments, as given.
        return unsafe { host_set(thread, affinity, previous) };
    }
    // SAFETY: the title passes a valid affinity to read.
    let mut asked = unsafe { *affinity };
    let (order, fast) = fast_first();
    let given = match mode {
        _ if asked.Group != 0 => asked.Mask,
        TitleAffinity::Keep | TitleAffinity::Free => asked.Mask,
        TitleAffinity::Fast => remap_mask(asked.Mask, order),
        TitleAffinity::Spread => spread_mask(asked.Mask, order, *fast),
    };
    static SAID: std::sync::Mutex<Vec<usize>> = std::sync::Mutex::new(Vec::new());
    {
        let mut said = SAID.lock().unwrap_or_else(|e| e.into_inner());
        if said.len() < 64 && !said.contains(&asked.Mask) {
            said.push(asked.Mask);
            tracing::info!(
                asked = format_args!("{:#x}", asked.Mask),
                given = format_args!("{given:#x}"),
                ?mode,
                "a title thread asks for these processors (VICTORY_TITLE_AFFINITY; logged once per mask)"
            );
        }
    }
    if mode == TitleAffinity::Free {
        // As if it were done: the thread keeps what it has, and the title is
        // told that as before.
        if !previous.is_null() {
            // SAFETY: the title's thread handle and its out pointer.
            return unsafe { GetThreadGroupAffinity(thread, previous) };
        }
        return 1;
    }
    if given != 0 {
        asked.Mask = given;
    }
    // SAFETY: the title's thread handle and out pointer, our copy of its affinity.
    unsafe { host_set(thread, &asked, previous) }
}

#[cfg(test)]
mod tests {
    use super::*;

    /// A Core Ultra 9 275HX: eight fast cores, sixteen slow ones.
    const FAST: [u8; 8] = [0, 1, 10, 11, 12, 13, 22, 23];

    fn hybrid() -> Vec<(u8, u8)> {
        (0..24u8).map(|p| (p, u8::from(FAST.contains(&p)))).collect()
    }

    fn mask(processors: &[u8]) -> usize {
        processors.iter().fold(0, |m, p| m | 1 << p)
    }

    #[test]
    fn the_titles_low_processors_are_the_fast_cores() {
        let order = order_fast_first(&hybrid());
        assert_eq!(order[..8], FAST);
        assert_eq!(remap_mask(0xFF, &order), mask(&FAST));
        assert_eq!(remap_mask(1 << 13, &order), 1 << order[13]);
        assert_eq!(remap_mask(0xFF_FFFF, &order), 0xFF_FFFF);
        // Past the host's processors a bit stays where it is.
        assert_eq!(remap_mask(1 << 40, &order), 1 << 40);
    }

    #[test]
    fn a_pool_past_the_fast_cores_may_run_on_any_slow_core() {
        let order = order_fast_first(&hybrid());
        let slow = 0xFF_FFFF & !mask(&FAST);
        assert_eq!(fastest(&hybrid()), 8);
        assert_eq!(spread_mask(0x1F00, &order, 8), slow);
        assert_eq!(spread_mask(0x3F00, &order, 8), slow);
        // One processor stays one core, and the fast ones stay one to one.
        assert_eq!(spread_mask(1 << 13, &order, 8), 1 << order[13]);
        assert_eq!(spread_mask(0xFF, &order, 8), mask(&FAST));
    }

    #[test]
    fn nothing_moves_where_all_cores_are_alike() {
        let alike: Vec<(u8, u8)> = (0..16u8).map(|p| (p, 0)).collect();
        let order = order_fast_first(&alike);
        assert_eq!(fastest(&alike), 16);
        for m in [0x1, 0xFF, 0x1F00, 0x2000, 0xFFFF] {
            assert_eq!(remap_mask(m, &order), m);
            assert_eq!(spread_mask(m, &order, 16), m);
        }
    }

    #[test]
    fn nothing_given_keeps_what_the_title_asks() {
        assert_eq!(mode_of(None), TitleAffinity::Keep);
        assert_eq!(mode_of(Some("free ")), TitleAffinity::Free);
        assert_eq!(mode_of(Some("fast")), TitleAffinity::Fast);
        assert_eq!(mode_of(Some("spread")), TitleAffinity::Spread);
    }
}
