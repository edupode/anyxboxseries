//! Buffers the lists need for one submission, kept for the next list instead
//! of made and freed each time: the ones the card writes and we read (read
//! backs) and the shared ones that a list's uploads use with `card_steps`.
//!
//! Making a buffer waits for the system to give its memory to the card
//! (`WaitForSynchronizationObjectFromCpu` inside `CreateCommittedResource` or
//! `MakeResident`), and holds locks of the driver that the other recording
//! threads wait for. Sampled in the world (`VICTORY_PROFILE`, RTX 5070 Ti
//! laptop, 2026-12-04, eight listing threads), thread time a frame: 115 ms
//! for the read backs of [`crate::texback`] alone in a session at 11.5 fps,
//! 225 ms in one at 6.5.
//!
//! Kept read backs: the idea and its order of sizes are Darner's
//! (`texback.rs` at e3dc83a, `DARNER_READBACK_POOL`, GPL-3.0-or-later).

use std::sync::atomic::{AtomicU64, Ordering};
use std::sync::{Mutex, OnceLock};

use windows::Win32::Graphics::Direct3D12::ID3D12Resource;

use super::{Chunk, Host, Spare};

/// The smallest size kept (a committed buffer's alignment).
const LEAST: u64 = 64 << 10;
/// Larger ones are made and freed: they are rare and would crowd the rest out.
const MOST: u64 = 16 << 20;
/// The most bytes kept of each kind while no list holds them.
const KEPT: u64 = 128 << 20;

/// `VICTORY_READBACK_POOL=0`: a read back is made for each copy, as before.
fn read_back_pool() -> bool {
    static ON: OnceLock<bool> = OnceLock::new();
    *ON.get_or_init(|| std::env::var_os("VICTORY_READBACK_POOL").is_none_or(|v| v != "0"))
}

/// `VICTORY_SHARED_POOL=0`: with `VICTORY_CARD_STEPS=2` a list's upload
/// buffers are made for each copy, as before (`VICTORY_UPLOAD_POOL` keeps
/// them only without it).
fn shared_pool() -> bool {
    static ON: OnceLock<bool> = OnceLock::new();
    *ON.get_or_init(|| std::env::var_os("VICTORY_SHARED_POOL").is_none_or(|v| v != "0"))
}

/// The size `size` bytes are kept as, if they are.
fn class(size: u64) -> Option<u64> {
    (size <= MOST).then(|| size.max(LEAST).next_power_of_two())
}

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
enum Kind {
    ReadBack,
    Shared,
}

static IDLE: [Mutex<Spare<Chunk>>; 2] = [const { Mutex::new(Spare::new()) }; 2];

/// Since the start, by kind (read backs, shared): taken from the kept ones, made.
static STATS: [AtomicU64; 4] = [const { AtomicU64::new(0) }; 4];

fn idle(kind: Kind) -> std::sync::MutexGuard<'static, Spare<Chunk>> {
    IDLE[kind as usize].lock().unwrap_or_else(|e| e.into_inner())
}

/// A buffer that goes back to the kept ones when it is dropped. As a buffer
/// of ours is freed there, nothing of the card's may use it any more then.
pub(crate) struct Lent {
    chunk: Option<Chunk>,
    class: Option<u64>,
    kind: Kind,
}

impl std::ops::Deref for Lent {
    type Target = ID3D12Resource;
    fn deref(&self) -> &ID3D12Resource {
        // (Taken only by the drop.)
        &self.chunk.as_ref().expect("a lent buffer").buffer
    }
}

impl Drop for Lent {
    fn drop(&mut self) {
        let Some(chunk) = self.chunk.take() else { return };
        let Some(class) = self.class else { return };
        let refused = idle(self.kind).give(chunk, class, KEPT);
        // Freed outside the lock.
        drop(refused);
    }
}

fn lend(kind: Kind, size: u64, pooled: bool, make: impl FnOnce(u64) -> Option<Chunk>) -> Option<(Lent, bool)> {
    let class = if pooled { class(size) } else { None };
    if let Some(class) = class
        && let Some(chunk) = { idle(kind).take(class) }
    {
        STATS[kind as usize * 2].fetch_add(1, Ordering::Relaxed);
        return Some((Lent { chunk: Some(chunk), class: Some(class), kind }, true));
    }
    let chunk = make(class.unwrap_or(size))?;
    STATS[kind as usize * 2 + 1].fetch_add(1, Ordering::Relaxed);
    Some((Lent { chunk: Some(chunk), class, kind }, false))
}

impl Host {
    /// [`Host::read_back_buffer`] of `size` bytes or more, kept for the next
    /// one when it is dropped. What it held before is still in it.
    pub(crate) fn lend_read_back(&self, size: u64) -> Option<Lent> {
        lend(Kind::ReadBack, size, read_back_pool(), |size| {
            Some(Chunk { buffer: self.read_back_buffer(size)?, data: 0 })
        })
        .map(|(lent, _)| lent)
    }

    /// [`Host::shared_buffer`] of `size` bytes or more, zeroed as a new one
    /// is, kept for the next one when it is dropped; its mapped address.
    pub(super) fn lend_shared(&self, size: u64) -> Option<(Lent, *mut u8)> {
        let (lent, used) = lend(Kind::Shared, size, shared_pool(), |size| {
            let (buffer, data) = self.shared_buffer(size)?;
            Some(Chunk { buffer, data: data as usize })
        })?;
        let data = lent.chunk.as_ref()?.data as *mut u8;
        if used {
            // SAFETY: the buffer's lasting mapping of at least `size` bytes,
            // which no list holds any more.
            unsafe { std::ptr::write_bytes(data, 0, size as usize) };
        }
        Some((lent, data))
    }
}

/// With the PC short of memory, once a second: those nobody asked for since
/// the last time go; all of them if `all`.
pub(super) fn trim(all: bool) {
    for kind in [Kind::ReadBack, Kind::Shared] {
        let freed = {
            let mut idle = idle(kind);
            if all {
                (idle.bytes, idle.low) = (0, 0);
                std::mem::take(&mut idle.kept)
            } else {
                idle.trim()
            }
        };
        // Freed outside the lock.
        drop(freed);
    }
}

/// For the log: read backs taken from the kept ones and made, then shared
/// buffers the same, since the start; bytes kept now.
pub(crate) fn stats() -> ([u64; 4], u64) {
    (std::array::from_fn(|i| STATS[i].load(Ordering::Relaxed)), idle(Kind::ReadBack).bytes + idle(Kind::Shared).bytes)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn sizes_are_kept_as_powers_of_two_and_large_ones_not() {
        assert_eq!(class(1), Some(LEAST));
        assert_eq!(class(LEAST + 1), Some(2 * LEAST));
        assert_eq!(class(MOST), Some(MOST));
        assert_eq!(class(MOST + 1), None);
    }

    /// What the sweep does once a second with the PC short of memory: the
    /// buffers the frames use stay, what nobody asked for goes.
    #[test]
    fn a_sweep_keeps_what_was_asked_for_since_the_last() {
        let mut spare: Spare<u32> = Spare::new();
        for i in 0..4 {
            assert!(spare.give(i, LEAST, KEPT).is_none());
        }
        // The first sweep knows no window yet.
        assert!(spare.trim().is_empty());
        // A frame takes three of the four and gives them back.
        let taken: Vec<u32> = (0..3).map(|_| spare.take(LEAST).unwrap()).collect();
        for i in taken {
            assert!(spare.give(i, LEAST, KEPT).is_none());
        }
        assert_eq!(spare.trim(), [(0, LEAST)]);
        assert_eq!(spare.bytes, 3 * LEAST);
    }
}
